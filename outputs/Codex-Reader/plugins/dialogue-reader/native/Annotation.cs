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
   Point origin;
   volatile bool occupied,inFlight;
   public void Reset(){
     mouseDown=dragging=originBody=occupied=false;last=IntPtr.Zero;logic.Reset();probeAt=0;observeUntil=0;serial++;
   }
   static bool HasSelectionOrPopup(Scan s){
     if(s==null||s.Document==null||Native.GetForegroundWindow()!=s.Handle)return false;
     try{
       object raw;
       if(s.Document.TryGetCurrentPattern(TextPattern.Pattern,out raw)){
         var p=(TextPattern)raw;
         foreach(var t in p.GetSelection())
           if(t.CompareEndpoints(TextPatternRangeEndpoint.Start,t,TextPatternRangeEndpoint.End)!=0)return true;
       }
     }catch{}
     try{
       if(Native.GetForegroundWindow()!=s.Handle)return false;
       var focused=UI.FocusedElement;
       if(focused==null)return false;
       var type=focused.Current.ControlType;
       if(type==ControlType.Menu||type==ControlType.MenuItem)return true;
       if(type!=ControlType.Edit&&type!=ControlType.ComboBox)return false;
       // A comment editor is separate from the normal full-width bottom composer.
       var b=focused.Current.BoundingRectangle;
       if(b.IsEmpty||b.Right<=s.Frame.L||b.Left>=s.Frame.Rt||b.Bottom<=s.Frame.T||b.Top>=s.Frame.B)return false;
       bool composer=s.EditWidth>0&&Math.Abs(b.Width-s.EditWidth)<45*s.Dpi&&Math.Abs(b.Left-s.EditX)<35*s.Dpi&&Math.Abs(b.Top-s.EditY)<58*s.Dpi;
       return !composer||b.Left<s.BodyX-8*s.Dpi;
     }catch{return false;}
   }
   public bool HideFor(Scan scan,Rectangle toc,Rectangle ticks,bool toolPress){
     if(scan==null)return false;
     if(scan.Handle!=last){Reset();last=scan.Handle;}
     long now=time.ElapsedMilliseconds;Point cursor=Cursor.Position;
     bool pressed=Control.MouseButtons.HasFlag(MouseButtons.Left);
     if(pressed&&!mouseDown){
       origin=cursor;
       originBody=!toolPress&&!toc.Contains(origin)&&!ticks.Contains(origin)&&origin.X>=scan.BodyX-45*scan.Dpi&&origin.X<scan.BodyEnd+48*scan.Dpi&&origin.Y>=scan.Frame.T+51*scan.Dpi&&origin.Y<scan.Frame.B;
       mouseDown=true;
     }
     if(pressed&&originBody&&!toolPress&&(Math.Abs(origin.X-cursor.X)>3||Math.Abs(origin.Y-cursor.Y)>3))dragging=true;
     if(!pressed&&mouseDown){mouseDown=false;originBody=false;dragging=false;probeAt=0;}
     if((pressed&&originBody)||dragging||occupied||Control.ModifierKeys.HasFlag(Keys.Shift))observeUntil=now+1300;
     if(!inFlight&&now>=probeAt&&!toolPress&&now<observeUntil){
       probeAt=now+(dragging||occupied||now<logic.Until?145:340);
       inFlight=true;int seq=serial;
       ThreadPool.QueueUserWorkItem(o=>{
         var tm=System.Diagnostics.Stopwatch.StartNew();
         try{bool b=HasSelectionOrPopup(scan);if(seq==serial)occupied=b;}
         finally{tm.Stop();Interlocked.Increment(ref samples);Interlocked.Add(ref sumTicks,tm.ElapsedTicks);if(tm.ElapsedTicks>maxTicks)Interlocked.Exchange(ref maxTicks,tm.ElapsedTicks);inFlight=false;}
       });
     }
     bool h=logic.Block(now,dragging||occupied);if(h&&!hiddenLast)hides++;hiddenLast=h;return h;
   }
 }
}
