using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using UI=System.Windows.Automation.AutomationElement;

namespace SideRead {
 // Use real Windows UI Automation providers on our own nonactivating fixture.
 // No access to the actual foreground application, no simulated mouse or keys.
 class EditorTests {
  sealed class Host:Form {
   protected override bool ShowWithoutActivation{get{return true;}}
   protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x00000080;return c;}}
  }
  static int checks;
  static void Need(bool test,string message){checks++;if(!test)throw new Exception(message);}
  static UI Poll(Scan s,Rectangle toc,UI existing,IntPtr focus){
   UI result=null;Exception failure=null;
   var t=new Thread(delegate(){
    try{
     bool ordinary;
     result=Annotation.FindEditor(s,toc,Rectangle.Empty,existing,()=>UI.FromHandle(focus),out ordinary);
    }catch(Exception e){failure=e;}
   });
   t.IsBackground=true;t.SetApartmentState(ApartmentState.MTA);t.Start();
   var deadline=DateTime.UtcNow.AddSeconds(8);
   while(t.IsAlive&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(3);}
   if(t.IsAlive)throw new Exception("UI Automation timed out");
   if(failure!=null)throw failure;
   return result;
  }
  [STAThread] static void Main(){
   try{Native.SetProcessDpiAwarenessContext((IntPtr)(-4));}catch{}
   Application.EnableVisualStyles();
   using(var host=new Host{StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(20,20,790,540),Opacity=0,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None})
   using(var composer=new TextBox{Multiline=true,Bounds=new Rectangle(265,420,460,88)})
   using(var action=new Button{Bounds=new Rectangle(190,280,80,38)}) {
    host.Controls.AddRange(new Control[]{composer,action});host.Show();Application.DoEvents();
    var frame=host.Bounds;
    var s=new Scan{Dpi=1,Frame=new Native.R{L=frame.Left,T=frame.Top,Rt=frame.Right,B=frame.Bottom},BodyX=265,BodyEnd=745,
       EditX=composer.PointToScreen(Point.Empty).X,EditY=composer.PointToScreen(Point.Empty).Y,EditWidth=composer.Width,EditHeight=composer.Height};
    var toc=new Rectangle(65,92,200,380);
    Need(Poll(s,toc,null,composer.Handle)==null,"main composer");
    Need(Poll(s,toc,null,action.Handle)==null,"comment button before popup");
    foreach(bool rich in new[]{false,true}){
     UI active;
     using(var input=rich?(TextBoxBase)new RichTextBox():new TextBox{Multiline=true}){
      input.Bounds=new Rectangle(220,173,297,72);host.Controls.Add(input);Application.DoEvents();
      active=Poll(s,toc,null,input.Handle);
      Need(active!=null,"detect "+input.GetType().Name);
      input.Height+=60;Application.DoEvents();
      active=Poll(s,toc,active,action.Handle);
      Need(active!=null,"keep hidden with toolbar focused");
      input.Hide();Application.DoEvents();
      Need(Poll(s,toc,active,action.Handle)==null,"hidden input must release");
      input.Show();Application.DoEvents();
      active=Poll(s,toc,null,input.Handle);
      Need(active!=null,"reopened editor");
     }
     Application.DoEvents();
     Need(Poll(s,toc,active,composer.Handle)==null,"destroyed editor releases");
    }
    Console.WriteLine("PASS "+checks+" live UIA provider tests: TextBox, RichTextBox, action button, composer, hide, show, destroy.");
   }
  }
 }
}
