using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
namespace SideRead{
 internal sealed partial class ReaderMenu {
  [DllImport("user32.dll")]static extern uint GetRegisteredRawInputDevices([Out] MouseDevice[] devices,ref uint count,uint size);
  internal static int RegisteredCount(){
   uint count=0;
   GetRegisteredRawInputDevices(null,ref count,DeviceBytes);
   if(count==0)return 0;
   var list=new MouseDevice[count];
   GetRegisteredRawInputDevices(list,ref count,DeviceBytes);
   return list.Count(q=>q.page==1&&q.usage==2);
  }
  internal void FocusTest(){origin=(IntPtr)1234;CheckForeground((IntPtr)9876);}
  internal void EscapeTest(){
   var m=Message.Create(Handle,WmHotkey,(IntPtr)EscapeId,IntPtr.Zero);
   WndProc(ref m);
  }
  internal void SameWindowCheck(){origin=(IntPtr)1234;CheckForeground((IntPtr)1234);}
  internal void TestEsc(){var m=new Message();ProcessCmdKey(ref m,Keys.Escape);}
 }
 class Fixture : Form{
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x00000080;return c;}}
 }
 class TestDismiss {
  static int checks;static int escClaims,rawClaims;
  static void Need(bool b,string label){checks++;if(!b)throw new Exception(label);}
  static void Open(ReaderMenu m,Fixture owner,bool tray=false){
    if(tray)m.Show(new Point(220,140));else m.Show(owner,new Point(125,70));
    Need(m.Visible&&m.Watching&&m.Timing,"not watching");if(m.HasMouseEvents)rawClaims++;if(m.HasEscape)escClaims++;else if(rawClaims==1)Console.WriteLine("Initial Esc failure code "+m.EscapeError);
  }
  static void Shut(ReaderMenu m,string test){
    Need(!m.Visible&&!m.Watching&&!m.Timing&&!m.HasEscape&&!m.HasMouseEvents,"leaked handler "+test);
    Need(ReaderMenu.RegisteredCount()==0,"mouse registration not released after "+test);
  }
  static ReaderMenu Create(int width){
    var m=new ReaderMenu(width);m.Opacity=0;
    m.Add("复制小标题",Symbol.Copy,null);
    m.Add("恢复目录默认位置",Symbol.Reset,null);m.Split();
    m.Add("自定义问答短线",Symbol.Lines,null,true);
    m.Add("退出对话阅读",Symbol.Exit,null);m.Prepare(1,false);
    return m;
  }
  static void Run(){
   Need(ReaderMenu.RegisteredCount()==0,"unexpected existing mouse listener");
   Need(ReaderMenu.IsDown(1)&&ReaderMenu.IsDown(4)&&ReaderMenu.IsDown(16)&&ReaderMenu.IsDown(64)&&ReaderMenu.IsDown(256),"button mapping");
   Need(!ReaderMenu.IsDown(0)&&!ReaderMenu.IsDown(0x2aa)&&!ReaderMenu.IsDown(0xc00),"release or wheel classified as down");
   using(var f=new Fixture{ShowInTaskbar=false,Opacity=0,Bounds=new Rectangle(10,10,650,500)})
   using(var menu=Create(224))using(var tick=Create(192)){
    f.Show();Application.DoEvents();int invoked=0;
    menu.Items[0].Click+=(o,e)=>invoked++;
    foreach(var z in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f})foreach(var dark in new[]{true,false}){
     foreach(var pair in new[]{new{m=menu,tray=false},new{m=tick,tray=false},new{m=menu,tray=true}}){
      var m=pair.m;m.Prepare(z,dark);
      Open(m,f,pair.tray);
      var rect=m.Bounds;
      var inside=m.PointToScreen(new Point(m.Width/2,m.Items[0].Bounds.Top+m.Items[0].Height/2));
      m.OutsidePress(inside);Need(m.Visible,"internal press");
      m.SameWindowCheck();Need(m.Visible,"focus unchanged");
      m.OutsidePress(new Point(rect.Right+1,rect.Top+10));Shut(m,"outside");
      Open(m,f,pair.tray);m.OutsidePress(new Point(m.Left-1,m.Bottom-2));Shut(m,"left");
      Open(m,f,pair.tray);m.OutsidePress(new Point(m.Left+22,m.Bottom));Shut(m,"below");
      Open(m,f,pair.tray);m.OutsidePress(new Point(m.Left+22,m.Top-5));Shut(m,"above");
      Open(m,f,pair.tray);m.TestEsc();Shut(m,"Escape");
      Open(m,f,pair.tray);m.EscapeTest();Shut(m,"external Escape");
      Open(m,f,pair.tray);m.FocusTest();Shut(m,"focus");
     }
    }
    Need(invoked==0,"external press triggered command");
    Open(menu,f);menu.Items[0].PerformClick();if(menu.Visible)menu.Close();Shut(menu,"command click");Need(invoked==1,"command must run once");
    Open(menu,f);Open(tick,f);Need(!menu.Visible&&tick.Visible&&tick.Watching,"replacement");tick.Close();Shut(tick,"replace");
    Open(menu,f);menu.Hide();Shut(menu,"Hide");
    using(var item=Create(192)){Open(item,f);item.Dispose();Need(ReaderMenu.RegisteredCount()==0,"dispose");}
    Console.WriteLine("PASS "+checks+" assertions, 3 entry paths, 7 DPI values, 2 themes, inside, 4 outside directions, escape, commands, hide, reopen, disposal. Mouse registered "+rawClaims+", Esc registered "+escClaims+".");
   }
  }
  [STAThread]static void Main(){
    try{Native.SetProcessDpiAwarenessContext((IntPtr)(-4));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Run();}
    catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);Environment.ExitCode=2;}
  }
 }
}
