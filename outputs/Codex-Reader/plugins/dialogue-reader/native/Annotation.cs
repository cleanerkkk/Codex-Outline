using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using UI=System.Windows.Automation.AutomationElement;
using Rect=System.Windows.Rect;
namespace SideRead {
 // Focus and selection have different lifetimes. A click on the comment button
 // can clear the selection before the input is mounted.
 internal sealed class Avoidance {
   const int ReleaseDelay=410;
   long next,quickUntil,selectUntil,until;
   public bool Block(long now,bool active) {
     if(active)until=now+ReleaseDelay;
     return active||now<until;
   }
   public void Wake(long now){next=0;quickUntil=now+720;}
   public void ObserveSelection(long now){selectUntil=now+1300;}
   public bool CheckSelection(long now){return now<selectUntil;}
   public bool Due(long now,bool occupied,bool quiet=false){
     if(now<next)return false;
     // An idle check is just the focused element, never the conversation tree.
     next=now+(now<quickUntil?75:occupied||now<until||CheckSelection(now)?145:quiet?980:360);
     return true;
   }
   public void Reset(){next=quickUntil=selectUntil=until=0;}
 }
 internal sealed class Annotation {
   readonly Avoidance logic=new Avoidance();
   readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();
   IntPtr last;int serial;
   long sumTicks,maxTicks,samples;int hides,editorHides;bool hiddenLast;
   public string Cost(){
     var n=Interlocked.Read(ref samples);var total=Interlocked.Read(ref sumTicks);var peak=Interlocked.Read(ref maxTicks);
     return String.Format("n={0} meanMs={1:F3} longestMs={2:F3} hideCount={3} editorHides={4} editor={5}",n,total*1000.0/System.Diagnostics.Stopwatch.Frequency/Math.Max(1,n),peak*1000.0/System.Diagnostics.Stopwatch.Frequency,hides,editorHides,editor!=null);
   }
   bool mouseDown,dragging,originBody;
   Rectangle lastTOC,lastTicks;
   long controlAt=-10000;double controlY;bool pressedInTable;
   public double ActiveControlY{get{return time.ElapsedMilliseconds-controlAt<2400?controlY:Double.NaN;}}
   public static bool Near(Rectangle overlay,Rect area,float zoom,bool selection){
     if(overlay.IsEmpty||area.IsEmpty||area.Width<=0||area.Height<=0)return false;
     int x=(int)((selection?170:22)*zoom),y=(int)((selection?70:28)*zoom);
     return area.Left<overlay.Right+x&&area.Right>overlay.Left-x&&area.Top<overlay.Bottom+y&&area.Bottom>overlay.Top-y;
   }
   public static bool IsOrdinaryControl(ControlType type){
     return type==ControlType.ComboBox||type==ControlType.ListItem||type==ControlType.List||type==ControlType.DataItem||type==ControlType.Table||type==ControlType.DataGrid||type==ControlType.Menu||type==ControlType.MenuItem||type==ControlType.TabItem;
   }
   // UI Automation often exposes just the editable part. Leave room for
   // the card's padding, its action buttons and the quote above the field.
   internal static bool CoversEditor(Scan s,Rectangle toc,Rectangle ticks,ControlType type,Rect b,bool rich,bool offscreen){
     if(offscreen||b.IsEmpty||b.Width<1||b.Height<1||b.Right<=s.Frame.L||b.Left>=s.Frame.Rt||b.Bottom<=s.Frame.T||b.Top>=s.Frame.B)return false;
     if(type!=ControlType.Edit&&(!rich||(type!=ControlType.Document&&type!=ControlType.Group&&type!=ControlType.Pane&&type!=ControlType.Custom&&type!=ControlType.Text)))return false;
     double z=s.Dpi;
     if(b.Width>s.Frame.Width*.88&&b.Height>s.Frame.Height*.55)return false;
     if(type!=ControlType.Edit&&b.Height>s.Frame.Height*.55)return false;
     // The ordinary composer grows upwards as the user types.
     if(s.EditWidth>0&&Math.Abs(b.Width-s.EditWidth)<45*z&&Math.Abs(b.Left-s.EditX)<35*z&&
          (Math.Abs(b.Top-s.EditY)<58*z||Math.Abs(b.Bottom-s.EditY-s.EditHeight)<60*z))return false;
     if(s.EditWidth==0&&b.Top>s.Frame.T+s.Frame.Height*.55&&b.Width>=s.BodyEnd-s.BodyX-90*z&&Math.Abs(b.Left-s.BodyX)<52*z)return false;
     // Do not suppress a floating editor just because its centre happens
     // to land over a table. Only an edit contained by the widget is inline.
     var local=b;local.Offset(0,-s.DisplayShift);
     foreach(var control in s.ContentControls)
       if(!control.IsEmpty&&control.Contains(local)&&!(type==ControlType.Document&&local==control))return false;
     var card=b;card.Inflate(62*z,76*z);
     return Near(toc,card,s.Dpi,false)||Near(ticks,card,s.Dpi,false);
   }
   Point origin;
   UI editor;
   bool selected;
   sealed class Result {
     public int Serial;public UI Editor;public bool Selection;
   }
   volatile bool inFlight;
   Result completed;
   public void Wake(){logic.Wake(time.ElapsedMilliseconds);}
   public void Reset(){
     mouseDown=dragging=originBody=selected=pressedInTable=hiddenLast=false;
     editor=null;last=IntPtr.Zero;logic.Reset();controlAt=-10000;lastTOC=lastTicks=Rectangle.Empty;serial++;
   }
   static bool HasSelection(Scan s,Rectangle toc,Rectangle ticks){
     if(s.Document==null)return false;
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
     return false;
   }
   static CacheRequest EditorProperties(){
     var request=new CacheRequest{TreeScope=TreeScope.Element};
     request.Add(UI.ControlTypeProperty);request.Add(UI.IsOffscreenProperty);
     request.Add(UI.BoundingRectangleProperty);request.Add(UI.IsKeyboardFocusableProperty);
     request.Add(UI.IsTextPatternAvailableProperty);request.Add(UI.IsValuePatternAvailableProperty);
     return request;
   }
   static bool IsEditor(UI node,Scan s,Rectangle toc,Rectangle ticks){
     var info=node.Cached;
     bool rich=info.IsKeyboardFocusable&&
       (true.Equals(node.GetCachedPropertyValue(UI.IsTextPatternAvailableProperty))||
        true.Equals(node.GetCachedPropertyValue(UI.IsValuePatternAvailableProperty)));
     return CoversEditor(s,toc,ticks,info.ControlType,info.BoundingRectangle,rich,info.IsOffscreen);
   }
   // Recheck the same control while the card is open, even when focus moves
   // to its buttons. No field value, name, typed text or clipboard is read.
   internal static UI FindEditor(Scan s,Rectangle toc,Rectangle ticks,UI prior,Func<UI> focus,out bool ordinary){
     ordinary=false;
     var props=EditorProperties();
     if(prior!=null)try{
       var node=prior.GetUpdatedCache(props);
       if(IsEditor(node,s,toc,ticks))return node;
     }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
     UI focused;
     using(props.Activate())focused=focus();
     if(focused==null)return null;
     ordinary=IsOrdinaryControl(focused.Cached.ControlType);
     return !ordinary&&IsEditor(focused,s,toc,ticks)?focused:null;
   }
   void Probe(Scan s,Rectangle toc,Rectangle ticks,bool checkSelection){
     var prior=editor;var result=new Result{Serial=serial};inFlight=true;
     ThreadPool.QueueUserWorkItem(o=>{
       var tm=System.Diagnostics.Stopwatch.StartNew();
       try{
         if(Native.GetForegroundWindow()!=s.Handle)return;
         bool ordinary;
         result.Editor=FindEditor(s,toc,ticks,prior,()=>UI.FocusedElement,out ordinary);
         if(result.Editor==null&&checkSelection&&!ordinary&&Native.GetForegroundWindow()==s.Handle)
           result.Selection=HasSelection(s,toc,ticks);
         if(Native.GetForegroundWindow()==s.Handle)Interlocked.Exchange(ref completed,result);
       }catch(Exception){
         // A disappearing provider is a missed sample. Let the short release
         // delay bridge a focus transition, then try again on the next tick.
         Interlocked.Exchange(ref completed,result);
       }finally{
         tm.Stop();Interlocked.Increment(ref samples);Interlocked.Add(ref sumTicks,tm.ElapsedTicks);
         if(tm.ElapsedTicks>maxTicks)Interlocked.Exchange(ref maxTicks,tm.ElapsedTicks);inFlight=false;
       }
     });
   }
   // The non-activating overlay's message queue may miss a click in Codex.
   // Check only the physical left button while the host is in front.
   [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
   public bool HideFor(Scan scan,Rectangle toc,Rectangle ticks,bool toolPress,bool quiet=false){
     if(scan==null)return false;
     if(scan.Handle!=last){Reset();last=scan.Handle;}
     long now=time.ElapsedMilliseconds;Point cursor=Cursor.Position;
     if(!hiddenLast){lastTOC=toc;lastTicks=ticks;}
     var fresh=Interlocked.Exchange(ref completed,null);
     if(fresh!=null&&fresh.Serial==serial){
       if(editor==null&&fresh.Editor!=null)editorHides++;
       editor=fresh.Editor;selected=fresh.Selection;
     }
     bool embedded=scan.IsControl(cursor.X,cursor.Y);
     if(embedded){controlY=cursor.Y;controlAt=now;}
     bool pressed=GetAsyncKeyState(1)<0;
     if(pressed&&!mouseDown){
       origin=cursor;pressedInTable=embedded;
       var a=new Rect(origin.X,origin.Y,1,1);
       bool inHost=!toolPress&&!lastTOC.Contains(origin)&&!lastTicks.Contains(origin);
       originBody=inHost&&!embedded&&origin.X>=scan.BodyX-45*scan.Dpi&&origin.X<scan.BodyEnd+48*scan.Dpi&&origin.Y>=scan.Frame.T+51*scan.Dpi&&origin.Y<scan.Frame.B&&(Near(lastTOC,a,scan.Dpi,true)||Near(lastTicks,a,scan.Dpi,true));
       if(inHost&&!embedded)logic.Wake(now);
       mouseDown=true;
     }
     if(pressedInTable&&pressed&&editor==null){
       if(selected||dragging||hiddenLast||logic.CheckSelection(now)){serial++;selected=dragging=hiddenLast=false;logic.Reset();}
       return false;
     }
     if(pressed&&originBody&&!toolPress&&(Math.Abs(origin.X-cursor.X)>3||Math.Abs(origin.Y-cursor.Y)>3))dragging=true;
     if(!pressed&&mouseDown){
       if(!toolPress&&!pressedInTable)logic.Wake(now);
       mouseDown=originBody=dragging=pressedInTable=false;
     }
     if(dragging||selected||(!embedded&&Control.ModifierKeys.HasFlag(Keys.Shift)))logic.ObserveSelection(now);
     if(!inFlight&&!toolPress&&(!lastTOC.IsEmpty||!lastTicks.IsEmpty)&&logic.Due(now,editor!=null||selected,quiet))
       Probe(scan,lastTOC,lastTicks,logic.CheckSelection(now));
     bool h=logic.Block(now,dragging||selected||editor!=null);if(h&&!hiddenLast)hides++;hiddenLast=h;return h;
   }
 }
}
