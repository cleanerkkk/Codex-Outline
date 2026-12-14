using System;
using System.Text;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Concurrent;
namespace SideRead {
 // Lives on the margin side. It owns only a pipe and a process handle.
 internal sealed class RecordHost:IDisposable {
  readonly IRecordSource data;
  readonly Action<string> trace;
  readonly Action failed;
  readonly object gate=new object();
  readonly BlockingCollection<RecordPacket> outgoing=new BlockingCollection<RecordPacket>();
  Process child;int hostRequest=-1,childRequest=-1;
  public readonly int Serial;
  public readonly bool Allowed;
  volatile bool stopped,closed,connected,detached;
  public int ProcessId{get;private set;}
  public bool Running{get{try{return !stopped&&!closed&&child!=null&&!child.HasExited;}catch{return false;}}}
  public RecordHost(IRecordSource s,bool allowed,Action<string> diagnostics,Action fail){
   data=s;trace=diagnostics;failed=fail;Serial=data.Serial;Allowed=allowed;
  }
  public void Start(){
   string root=AppDomain.CurrentDomain.BaseDirectory;
   var file=Path.Combine(root,"DialogueRecords.exe");
   if(!File.Exists(file))throw new FileNotFoundException("Records viewer missing");
   var launch=new ProcessStartInfo(file,"--attached"){
    WorkingDirectory=root,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Normal,
    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
    StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
   };
   // WinExe is the interactive window. Do not inherit the overlay's hidden
   // startup mode, command line contents, Codex session or provider credentials.
   launch.EnvironmentVariables.Clear();
   foreach(var k in new[]{"SystemRoot","WINDIR","TEMP","TMP","USERPROFILE","APPDATA","LOCALAPPDATA","ProgramData","SystemDrive","HOMEDRIVE","HOMEPATH","COMPUTERNAME","USERDOMAIN","USERNAME","SESSIONNAME","PATH"}){
    var v=Environment.GetEnvironmentVariable(k);if(v!=null)launch.EnvironmentVariables[k]=v;
   }
   child=Process.Start(launch);
   ProcessId=child.Id;
   child.ErrorDataReceived+=(o,e)=>{};child.BeginErrorReadLine();
   data.Response+=Reply;
   var writer=RecordPacket.Writer(child.StandardInput.BaseStream);
   var reader=child.StandardOutput;
   new Thread(()=>WriteLoop(writer)){Name="Record requests",IsBackground=true}.Start();
   new Thread(()=>ReadLoop(reader)){Name="Record window",IsBackground=true}.Start();
   trace("event=viewer-start pid="+ProcessId);
  }
  internal void Present(Rectangle screen,float scale,bool dark){
   Send(new RecordPacket{action="show",serial=Serial,allowed=Allowed&&data.Serial==Serial,x=screen.X,y=screen.Y,w=screen.Width,h=screen.Height,scale=scale,dark=dark});
  }
  public void InvalidateIfChanged(){
   if(closed||stopped||detached||data.Serial==Serial)return;
   detached=true;
   Send(new RecordPacket{action="changed",serial=Serial});
  }
  void Send(RecordPacket p){
   if(stopped||closed)return;
   try{outgoing.TryAdd(p);}catch(InvalidOperationException){}
  }
  void WriteLoop(StreamWriter writer){
   try{
    var json=RecordPacket.Json();
    foreach(var p in outgoing.GetConsumingEnumerable()){
      if(p.result!=null&&(data.Serial!=Serial||stopped||detached))continue;
      writer.WriteLine(json.Serialize(p));
    }
   }catch(Exception ex){trace("event=viewer-write type="+ex.GetType().Name);}
   finally{try{writer.Close();}catch{}}
  }
  void ReadLoop(StreamReader reader){
    try{
     var json=RecordPacket.Json();string line;
     while((line=reader.ReadLine())!=null){
       if(line.Length>2000)continue;
       var p=json.Deserialize<RecordPacket>(line);
       if(p==null)continue;
       if(p.action=="closed"){closed=true;break;}
       if(p.action=="shown"){connected=true;trace("event=viewer-confirmed");continue;}
       if(p.action=="status"&&p.status!=null){trace(p.status);continue;}
       if(p.action!="get"||stopped||detached||!Allowed||p.serial!=Serial||data.Serial!=Serial)continue;
       if(p.mode!="list"&&p.mode!="log"&&p.mode!="rules"&&p.mode!="talk")continue;
       lock(gate){
         childRequest=p.seq;hostRequest=data.Request(Serial,p.mode,p.id,p.raw);
         if(hostRequest<0)Send(new RecordPacket{action="failed",seq=childRequest,serial=Serial});
       }
     }
    }catch(Exception ex){trace("event=viewer-read type="+ex.GetType().Name);}
    finally{
     bool error=!connected&&!closed&&!stopped;closed=true;
     data.Response-=Reply;
     try{outgoing.CompleteAdding();}catch{}
     trace("event=viewer-end connected="+connected);
     if(error)failed();
    }
  }
  void Reply(MoreData reply){
    lock(gate){
      if(stopped||closed||detached||!Allowed||data.Serial!=Serial||reply==null||reply.seq!=hostRequest)return;
      var msg=new MoreData{seq=childRequest,logs=reply.logs,body=reply.body,masked=reply.masked,clipped=reply.clipped};
      hostRequest=-1;Send(new RecordPacket{action="result",serial=Serial,result=msg});
    }
  }
  public void Dispose(){
   if(stopped)return;
   stopped=true;data.Response-=Reply;
   try{outgoing.CompleteAdding();}catch{}
   // EOF closes our own child; never kill processes by name.
   if(child!=null){
     var old=child;
     ThreadPool.QueueUserWorkItem(o=>{try{old.WaitForExit(3000);old.Dispose();}catch{}});
   }
  }
 }
}
