using System;
using System.Drawing;
using System.Windows.Automation;
using Rect=System.Windows.Rect;

namespace SideRead {
 class AnnotationTests {
  static int n;
  static void Check(bool ok,string message){n++;if(!ok)throw new Exception(message);}
  static void Timing(){
   var a=new Avoidance();
   Check(a.Due(0,false)&&!a.CheckSelection(0),"idle editor check without a selection");
   Check(!a.Due(30,false),"do not check on every frame");
   a.ObserveSelection(40);
   Check(!a.CheckSelection(2000),"old selection expires");
   a.Wake(2000);
   Check(a.Due(2000,false)&&!a.CheckSelection(2000),"independent comment click after delayed selection");
   Check(!a.Due(2030,false)&&a.Due(2090,false),"deferred popup mount");
   Check(a.Block(2100,true),"cover immediately");
   Check(a.Block(2370,false),"survive temporary loss of focus");
   for(int now=2400;now<9000;now+=120)Check(a.Block(now,true),"editing beyond previous timeout");
   Check(a.Block(9289,false)&&!a.Block(9290,false),"resume after closing");
   Check(a.Due(9590,false)&&a.Due(9950,false),"keyboard and missed mouse click fallback");
   a.Block(10000,true);a.Reset();
   Check(!a.Block(10001,false)&&a.Due(10001,false),"do not retain another chat's state");
   a.Reset();
   Check(a.Due(11000,false,true)&&!a.Due(11500,false,true),"idle checks back off");
   a.Wake(11520);Check(a.Due(11520,false),"input cancels the idle delay");
   Check(a.Due(12270,true,true)&&a.Due(12420,true,true),"never delay an open editor");
  }
  static void Geometry(float z,int left,int top){
   Func<int,int> px=k=>(int)Math.Round(k*z);
   Func<int,int,int,int,Rect> box=(x,y,w,h)=>new Rect(left+px(x),top+px(y),px(w),px(h));
   Func<int,int,int,int,Rectangle> area=(x,y,w,h)=>new Rectangle(left+px(x),top+px(y),px(w),px(h));
   var s=new Scan{Dpi=z,Frame=new Native.R{L=left,T=top,Rt=left+px(1800),B=top+px(960)},
       BodyX=left+px(690),BodyEnd=left+px(1440),EditX=left+px(710),EditY=top+px(832),EditWidth=px(710),EditHeight=px(55)};
   var toc=area(395,145,250,490);var ticks=area(300,230,44,330);
   Func<ControlType,Rect,bool> check=(ct,b)=>Annotation.CoversEditor(s,toc,ticks,ct,b,true,false);
   var popup=box(510,257,302,80);
   Check(check(ControlType.Edit,popup),"editor over toc");
   Check(check(ControlType.Edit,box(690,280,325,54)),"card overlaps but textbox itself does not");
   Check(check(ControlType.Edit,box(520,690,304,45)),"toolbar above textbox");
   Check(check(ControlType.Document,popup)&&check(ControlType.Group,popup)&&check(ControlType.Custom,popup),"rich editor");
   Check(!Annotation.CoversEditor(s,toc,ticks,ControlType.Group,popup,false,false),"ordinary container");
   Check(!Annotation.CoversEditor(s,toc,ticks,ControlType.Edit,popup,true,true),"hidden editor");
   Check(!check(ControlType.Document,box(0,0,1800,960)),"whole document");
   Check(!check(ControlType.Button,popup)&&!check(ControlType.ComboBox,popup),"ordinary components");
   Check(!check(ControlType.Edit,box(1110,160,300,50)),"distant field");
   Check(Annotation.CoversEditor(s,Rectangle.Empty,ticks,ControlType.Edit,box(322,310,150,48),false,false),"question rail only");
   toc=area(784,222,238,605);
   Check(check(ControlType.Edit,box(840,355,270,72)),"moved directory");
   Check(!check(ControlType.Edit,box(710,832,710,55))&&!check(ControlType.Edit,box(710,660,710,227)),"composer normal and expanded");
   s.ContentControls.Add(box(730,310,570,320));
   Check(!check(ControlType.Edit,box(768,350,210,40)),"ordinary table cell");
   Check(check(ControlType.Edit,box(710,350,270,75)),"comment overlaps a table without being a cell");
   s.DisplayShift=px(-140);
   Check(!check(ControlType.Edit,box(768,210,210,40)),"scrolled table");
   Check(!check(ControlType.Edit,Rect.Empty),"invalid rectangle");
  }
  static void Main(){
   Timing();
   foreach(float z in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f}){
    Geometry(z,0,0);Geometry(z,-5875,-1140);Geometry(z,2520,140);
   }
   Console.WriteLine("PASS "+n+" annotation scenarios: delayed activation, retention, dismissal, 7 scales, rail, moved outline, tables, composer.");
  }
 }
}
