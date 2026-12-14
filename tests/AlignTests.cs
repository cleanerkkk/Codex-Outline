using System;
using System.Drawing;
using System.Threading;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using System.Collections.Generic;
using R=System.Windows.Rect;
namespace SideRead {
 class AlignTests {
  static int count=0;
  static void Ok(bool b,string msg){if(!b){Console.Error.WriteLine(msg);Environment.Exit(1);}count++;}
  [STAThread] static void Main(){
   foreach(float z in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f})foreach(double top in new[]{-1210,0,136,274,1960})foreach(int height in new[]{440,792,1300,1900}){
    var s=new Scan{Dpi=z};s.Scroll.Box=new R(600,top,1420,height);
    var goal=Landing.Y(s);Ok(goal==top+20*z,"inset");
    foreach(double extent in new[]{1.34,4.2,8.7,35,88,99.99}){
     var d=Landing.Distance(height,extent);
     foreach(double from in new[]{0d,0.32,20,50,89,100})foreach(double target in new[]{-35d,0,0.3,1,22,50,99.78,100,120}){
       double startY=goal+(target-from)/100*d;
       double percent=Landing.Percent(from,startY,goal,d);
       Ok(Math.Abs(percent-Math.Max(0,Math.Min(100,target)))<0.000001,"wrong target");
       if(target>0&&target<100)Ok(Math.Abs(startY-(percent-from)/100*d-goal)<.0001,"changing reading line");
     }
    }
   }
   Ok(double.IsNaN(Landing.Percent(0,123,100,0)),"empty");
   var p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rapid-placement.txt");
   var zone=new Rectangle(300,120,2900,1700);var home=new Point(450,340);
   using(var pos=new Placement(p)){
     for(int i=0;i<220;i++){
       var b=new Rectangle(600+i,510+i,500,650);
       pos.Press(new Point(0,0),home);pos.Move(b.Location,zone,b.Size,2);
       pos.Drop(zone,b,2);if(i!=219)pos.Reset();
     }
     pos.Flush();
     using(var r=new Placement(p))Ok(r.Resolve(zone,new Size(500,650),2,home)==new Point(819,729),"last write not applied");
     pos.Reset();pos.Flush();
     using(var r=new Placement(p))Ok(!r.Custom,"reset lost");
     for(int i=0;i<150;i++){pos.Press(Point.Empty,home);pos.Move(new Point(80,88),zone,new Size(400,405),1);pos.Drop(zone,new Rectangle(520,580,400,405),1);pos.Reset();}
     Thread.Sleep(280);
     Ok(File.ReadAllText(p)=="auto","delayed reset");
     pos.Press(Point.Empty,home);pos.Move(new Point(110,180),zone,new Size(300,350),1);
     pos.Drop(zone,new Rectangle(560,520,300,350),1);
   }
   using(var r=new Placement(p))Ok(r.Custom,"flush on shutdown");
   Console.WriteLine("PASS "+count+" align, edge and latest-write checks. Non-edge targets align to 20 logical pixels across all 7 scales.");
  }
 }
}
