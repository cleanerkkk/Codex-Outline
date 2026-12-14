using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using UI=System.Windows.Automation.AutomationElement;
namespace SideRead {
 // Decision logic has no dependency on the foreground window, for unit testing.
 internal sealed class Avoidance {
   public long Until;
   public bool Block(long now,bool active) {
     if(active)Until=now+410;
     return active||now<Until;
   }
   public void Reset(){Until=0;}
 }
 internal sealed class Annotation {
   readonly Avoidance logic=new Avoidance();
   readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();
   IntPtr last;long probeAt,observeUntil;int serial;
   long sumTicks,maxTicks,samples;int hides;bool hiddenLast;
   public string Cost(){
     var n=Interlocked.Read(ref samples);var total=Interlocked.Read(ref sumTicks);var peak=Interlocked.Read(ref maxTicks);
     return String.Format("n={0} meanMs={1:F3} longestMs={2:F3} hideCount={3}",n,total*1000.0/System.Diagnostics.Stopwatch.Frequency/Math.Max(1,n),peak*1000.0/System.Diagnostics.Stopwatch.Frequency,hides);
   }
   bool mouseDown,dragging,originBody;
   Rectangle lastTOC,lastTicks;
   long controlAt=-10000;double controlY;bool pressedInTable;
   public double ActiveControlY{get{return time.ElapsedMilliseconds-controlAt<2400?controlY:Double.NaN;}}
   public static bool Near(Rectangle overlay,System.Windows.Rect area,float zoom,bool selection){
     if(overlay.IsEmpty||area.IsEmpty||area.Width<=0||area.Height<=0)return false;
     int x=(int)((selection?170:22)*zoom),y=(int)((selection?70:28)*zoom);
     return area.Left<overlay.Right+x&&area.Right>overlay.Left-x&&area.Top<overlay.Bottom+y&&area.Bottom>overlay.Top-y;
   }
   public static bool IsOrdinaryControl(ControlType type){
     return type==ControlType.ComboBox||type==ControlType.ListItem||type==ControlType.List||type==ControlType.DataItem||type==ControlType.Table||type==ControlType.DataGrid||type==ControlType.Menu||type==ControlType.MenuItem||type==ControlType.TabItem;
   }
   Point origin;
   volatile bool occupied,inFlight;
   public void Reset(){
     mouseDown=dragging=originBody=occupied=pressedInTable=false;last=IntPtr.Zero;logic.Reset();probeAt=0;observeUntil=0;controlAt=-10000;lastTOC=lastTicks=Rectangle.Empty;serial++;
   }
   static bool HasSelectionOrPopup(Scan s,Rectangle toc,Rectangle ticks){
     if(s==null||s.Document==null||Native.GetForegroundWindow()!=s.Handle)return false;
     UI focused=null;
     try{
       focused=UI.FocusedElement;
       if(focused!=null&&IsOrdinaryControl(focused.Current.ControlType))return false;
     }catch{}
     try{
       object raw;
       if(s.Document.TryGetCurrentPattern(TextPattern.Pattern,out raw)){
         var p=(TextPattern)raw;
         foreach(var t in p.GetSelection()){
           if(t.CompareEndpoints(TextPatternRangeEndpoint.Start,t,TextPatternRangeEndpoint.End)==0)continue;
           foreach(var r in t.GetBoundingRectangles()){
             if(s.IsControl(r.Left+r.Width*.5,r.Top+r.Height*.5))continue;
             if(Near(toc,r,s.Dpi,true)||Near(ticks,r,s.Dpi,true))return true;
           }
         }
       }
     }catch{}
     try{
       if(Native.GetForegroundWindow()!=s.Handle||focused==null||focused.Current.ControlType!=ControlType.Edit)return false;
       // A comment editor is separate from the normal full-width bottom composer.
       var b=focused.Current.BoundingRectangle;
       if(b.IsEmpty||b.Right<=s.Frame.L||b.Left>=s.Frame.Rt||b.Bottom<=s.Frame.T||b.Top>=s.Frame.B)return false;
       bool composer=s.EditWidth>0&&Math.Abs(b.Width-s.EditWidth)<45*s.Dpi&&Math.Abs(b.Left-s.EditX)<35*s.Dpi&&Math.Abs(b.Top-s.EditY)<58*s.Dpi;
       if(composer||s.IsControl(b.Left+b.Width*.5,b.Top+b.Height*.5))return false;
       return Near(toc,b,s.Dpi,false)||Near(ticks,b,s.Dpi,false);
     }catch{return false;}
   }
   public bool HideFor(Scan scan,Rectangle toc,Rectangle ticks,bool toolPress){
     if(scan==null)return false;
     if(scan.Handle!=last){Reset();last=scan.Handle;}
     long now=time.ElapsedMilliseconds;Point cursor=Cursor.Position;
     if(!hiddenLast){lastTOC=toc;lastTicks=ticks;}
     bool embedded=scan.IsControl(cursor.X,cursor.Y);
     if(embedded){controlY=cursor.Y;controlAt=now;}
     bool pressed=Control.MouseButtons.HasFlag(MouseButtons.Left);
     if(pressed&&!mouseDown){
       origin=cursor;pressedInTable=embedded;
       var a=new System.Windows.Rect(origin.X,origin.Y,1,1);
       originBody=!toolPress&&!lastTOC.Contains(origin)&&!lastTicks.Contains(origin)&&!scan.IsControl(origin.X,origin.Y)&&origin.X>=scan.BodyX-45*scan.Dpi&&origin.X<scan.BodyEnd+48*scan.Dpi&&origin.Y>=scan.Frame.T+51*scan.Dpi&&origin.Y<scan.Frame.B&&(Near(lastTOC,a,scan.Dpi,true)||Near(lastTicks,a,scan.Dpi,true));
       mouseDown=true;
     }
     if(pressedInTable&&pressed){
        if(occupied||dragging||hiddenLast||observeUntil>0){serial++;occupied=dragging=hiddenLast=false;observeUntil=0;logic.Reset();}
        return false;
     }
     if(!pressed)pressedInTable=false;
     if(pressed&&originBody&&!toolPress&&(Math.Abs(origin.X-cursor.X)>3||Math.Abs(origin.Y-cursor.Y)>3))dragging=true;
     if(!pressed&&mouseDown){mouseDown=false;originBody=false;dragging=false;probeAt=0;}
     if(dragging||occupied||(!embedded&&Control.ModifierKeys.HasFlag(Keys.Shift)))observeUntil=now+1300;
     if(!inFlight&&now>=probeAt&&!toolPress&&now<observeUntil){
       probeAt=now+(dragging||occupied||now<logic.Until?145:340);
       inFlight=true;int seq=serial;
       var checkTOC=lastTOC;var checkTicks=lastTicks;
       ThreadPool.QueueUserWorkItem(o=>{
         var tm=System.Diagnostics.Stopwatch.StartNew();
         try{bool b=HasSelectionOrPopup(scan,checkTOC,checkTicks);if(seq==serial)occupied=b;}
         finally{tm.Stop();Interlocked.Increment(ref samples);Interlocked.Add(ref sumTicks,tm.ElapsedTicks);if(tm.ElapsedTicks>maxTicks)Interlocked.Exchange(ref maxTicks,tm.ElapsedTicks);inFlight=false;}
       });
     }
     bool h=logic.Block(now,dragging||occupied);if(h&&!hiddenLast)hides++;hiddenLast=h;return h;
   }
 }
}
