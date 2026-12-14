using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
namespace SideRead {
 internal sealed class PipeSource:IRecordSource {
  public int Serial{get;private set;}
  int sequence;
  readonly StreamWriter writer;
  readonly JavaScriptSerializer json=RecordPacket.Json();
  public event Action<MoreData> Response;
  internal PipeSource(int serial,StreamWriter output){Serial=serial;writer=output;}
  internal void Send(RecordPacket msg){try{lock(writer)writer.WriteLine(json.Serialize(msg));}catch{}}
  public int Request(int serial,string mode,string id,bool raw){
    if(serial<=0||serial!=Serial)return -1;
    int seq=Interlocked.Increment(ref sequence);
    Send(new RecordPacket{action="get",seq=seq,serial=serial,mode=mode,id=id,raw=raw});return seq;
  }
  internal void Detach(){Serial=-1;}
  internal void Receive(MoreData d){var cb=Response;if(cb!=null)cb(d);}
  internal void Note(string text){Send(new RecordPacket{action="status",status=text});}
 }
 internal static class RecordsApp {
  [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
  [STAThread] static int Main(string[] args){
   if(args.Length!=1||args[0]!="--attached")return 2;
   try{
    try{SetProcessDpiAwarenessContext((IntPtr)(-4));}catch{}
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    using(var reader=RecordPacket.Reader(Console.OpenStandardInput()))
    using(var writer=RecordPacket.Writer(Console.OpenStandardOutput())){
      string intro=reader.ReadLine();if(String.IsNullOrEmpty(intro))return 3;
      var json=RecordPacket.Json();var show=json.Deserialize<RecordPacket>(intro);
      if(show==null||show.action!="show")return 4;
      var source=new PipeSource(show.serial,writer);
      using(var form=new DetailWindow(source,show.scale,show.dark,source.Note)){
        var handle=form.Handle;
        Action<RecordPacket> present=packet=>{
          if(form.IsDisposed||packet.serial!=source.Serial)return;
          var w=new Rectangle(packet.x,packet.y,packet.w,packet.h);
          if(w.Width<120||w.Height<120)w=Screen.PrimaryScreen.WorkingArea;
          form.SetTheme(packet.dark);
          form.Present(w,packet.allowed);
          if(form.Visible)source.Send(new RecordPacket{action="shown"});
        };
        form.FormClosed+=(o,e)=>source.Send(new RecordPacket{action="closed"});
        Application.ThreadException+=(o,e)=>source.Note("event=ui-exception type="+e.Exception.GetType().Name);
        var read=new Thread(()=>{
          try{
           string line;
           while((line=reader.ReadLine())!=null){
            RecordPacket p=json.Deserialize<RecordPacket>(line);
            if(p==null||p.serial!=source.Serial)continue;
            if(p.action=="changed"){source.Detach();continue;}
            if(p.action=="show")form.BeginInvoke((Action)(()=>present(p)));
            if(p.action=="result"&&p.result!=null)source.Receive(p.result);
            if(p.action=="failed")source.Receive(new MoreData{seq=p.seq,body="本机索引连接已中断，请重新打开扩展记录。"});
           }
          }catch(Exception ex){source.Note("event=viewer-pipe type="+ex.GetType().Name);}
          finally{try{if(!form.IsDisposed&&form.IsHandleCreated)form.BeginInvoke((Action)(()=>form.Close()));}catch{}}
        }){IsBackground=true,Name="Local record data"};
        form.BeginInvoke((Action)(()=>{present(show);read.Start();}));
        form.FormClosed+=(o,e)=>Application.ExitThread();
        Application.Run();
      }
    }
    return 0;
   }catch(Exception ex){try{Console.Error.WriteLine(ex.GetType().Name);}catch{}return 1;}
  }
 }
}
