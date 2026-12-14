using System;
using System.IO;
using System.Linq;
using System.Drawing;
using SideRead;
using R = System.Windows.Rect;
class PlacementTests{
 static int assertions=0;
 static void Assert(bool b,string m){assertions++; if(!b) {Console.Error.WriteLine("FAIL "+m);Environment.Exit(1);}}
 static void Main(){
  string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sample-placement.txt");
  int sets=0;
  foreach(float z in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f})
  foreach(bool labels in new[]{false,true})foreach(int count in new[]{1,2,3,14,15,16,43,76,500,3000})foreach(int start in new[]{-3840,0,320})foreach(int room in new[]{470,918}){
   Func<double,int> px=x=>(int)Math.Round(x*z);int left=start+px(290);
   var frame=new Native.R{L=start,T=-40,Rt=start+px(1920),B=px(room+150)};
   var screen=new Rectangle(frame.L,frame.T,frame.Width,frame.Height);
   var scan=new Scan{Frame=frame,MainX=start,BodyX=left+px(405),SideEnd=left,Dpi=z,EditY=frame.T+px(room+28)};
   scan.Scroll.Box=new R(left,frame.T+px(80),px(1550),px(room+70));
   if(labels)scan.MarkerBounds=new R(left+px(16),frame.T+px(100),px(36),px(Math.Min(room-10,count*10)));
   var rail=RailLayout.Calculate(scan,count);var previous=rail.Bounds;
   var o=new Outline{Current=scan,Zoom=z,Rail=rail,Valid=true};
   int bottom=scan.EditY-(int)Math.Ceiling(z*15);
   Assert(rail.Visible,"visibility");Assert(rail.Capacity>0&&rail.Capacity<=15,"window limit");
   Assert(!labels||rail.CoversHost,"native cover");
   int mid=rail.Bounds.Top+rail.Offset+rail.BlockHeight/2;
   Assert(Math.Abs(mid-(bottom+scan.Scroll.Box.Top)/2)<=2,"centering");
   Assert(rail.IndexAt(rail.RowY(0),0,0)==0,"first index");
   Assert(rail.IndexAt(rail.Bounds.Height,0,0)==-1,"trailing area");
   int first=0;
   for(int i=0;i<count;i++){
    first=rail.Follow(first,i);
    int r=i-first;int y=rail.RowY(r);
    Assert(r>=0&&r<rail.Capacity&&rail.IndexAt(y,first,0)==i,"reachable");
    Assert(y>0&&y<rail.Bounds.Height,"clipped");
    if(i>=rail.Capacity/2&&i<count-rail.Capacity/2)Assert(Math.Abs(r-rail.Capacity/2)<=1,"active centered");
   }
   var area=Placement.Area(o,screen);
   var size=new Size(px(245),px(190));
   Point orig=new Point(left+px(124),frame.T+px(155)),press=new Point(orig.X+px(18),orig.Y+px(18));
   var p=new Placement(null);
   p.Press(press,orig);
   var test=p.Move(new Point(press.X+px(2),press.Y),area,size,z);
   Assert(!p.Moving&&test==orig,"click/drag threshold");
   Point to=p.Move(new Point(press.X+px(211),press.Y+px(25)),area,size,z);
   Assert(p.Moving&&to.X==orig.X+px(211)&&to.Y==orig.Y+px(25),"exact pointer offsets");
   Assert(p.Drop(area,new Rectangle(to,size),z)&&p.Custom&&!p.Armed,"release");
   Assert(p.Resolve(area,size,z,orig)==to,"survives repaint");
   p.Press(press,to);
   foreach(int x in new[]{-30000,30000})foreach(int y in new[]{-12000,30000}){
     Point v=p.Move(new Point(x,y),area,size,z);
     Assert(area.Contains(new Rectangle(v,size)),"stays visible");
     Assert(!rail.Bounds.IntersectsWith(new Rectangle(v,size)),"independent");
   }
   p.Cancel();Assert(p.Resolve(area,size,z,orig)==to,"cancel");
   Assert(rail.Bounds==previous,"rail unchanged");
   Assert(p.Reset()&&p.Resolve(area,size,z,orig)==orig,"restore default");sets++;
  }
  var save=new Placement(file);save.Reset();
  Rectangle zone=new Rectangle(100,80,1300,900),b=new Rectangle(377,224,288,350);
  save.Press(new Point(40,40),new Point(100,80));save.Move(new Point(317,184),zone,b.Size,1);save.Drop(zone,b,1);save.Flush();
  var reopen=new Placement(file);Assert(reopen.Custom&&reopen.Resolve(zone,b.Size,1,Point.Empty)==b.Location,"persistence");
  Rectangle dbl=new Rectangle(-2200,180,2600,1800);
  Assert(reopen.Resolve(dbl,new Size(576,700),2,Point.Empty)==new Point(-1646,468),"DPI resize");
  reopen.Reset();reopen.Flush();Assert(!new Placement(file).Custom,"reset persisted");
  File.WriteAllText(file,"NaN|420");Assert(!new Placement(file).Custom,"invalid coordinates ignored");
  Console.WriteLine("PASS {0} geometries, {1} checks: vertical centering, 1-3000 prompts, hit testing, drag threshold, capture state, independent rail, DPI, restore.",sets,assertions);
 }
}
