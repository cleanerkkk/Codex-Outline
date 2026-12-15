using System;
using System.Windows.Automation;
using System.Threading;
using System.Diagnostics;
using System.Linq;
using UI=System.Windows.Automation.AutomationElement;
using Rect=System.Windows.Rect;
namespace SideRead {
 class MoveResult{public bool Moved,Issued;public string Result="";public double Top,Final;}
 // A single reading line shared by headings and questions. UIA uses
 // physical screen pixels, so this inset is scaled exactly once.
 internal static class Landing {
   internal const double Inset=20;
   internal static double Y(Scan s){
     double top=s.Scroll.Box.IsEmpty||s.Scroll.Box.Height<=0?s.Frame.T+82*s.Dpi:s.Scroll.Box.Top;
     return top+Inset*s.Dpi;
   }
   internal static double Distance(double height,double view){
     return (height>0&&view>0&&view<100)?height*(100.0/view-1.0):0;
   }
   internal static double Percent(double current,double y,double goal,double length){
     if(length<=0||Double.IsNaN(y)||Double.IsNaN(current)||Double.IsNaN(goal))return double.NaN;
     return Math.Max(0,Math.Min(100,current+(y-goal)*100.0/length));
   }
 }
 class PageScroll{
   public UI Node;public ScrollPattern Pattern;
   public Rect Box;
   public double View=-1,Percent=-1;
   public int Count;
   public static PageScroll Identify(Scan s){
     var result=new PageScroll();
     if(s.Document==null)return result;
     double score=0;
     if(s.Pane!=null)try{
       object raw;
       if(s.Pane.Node.TryGetCurrentPattern(ScrollPattern.Pattern,out raw)){
         var scroll=(ScrollPattern)raw;
         var p=scroll.Current;
         if(p.VerticallyScrollable)return new PageScroll{Node=s.Pane.Node,Box=s.Pane.Box,Pattern=scroll,View=p.VerticalViewSize,Percent=p.VerticalScrollPercent,Count=1};
         // A short conversation has nothing to scroll. A nested code block
         // or a table with its own scrollbar must not become the chat.
         return result;
       }
     }catch(ElementNotAvailableException){return result;}catch(InvalidOperationException){}
     try{
       var cc=new CacheRequest();cc.Add(UI.BoundingRectangleProperty);cc.Add(ScrollPattern.Pattern);cc.Add(ScrollPattern.VerticallyScrollableProperty);cc.Add(ScrollPattern.VerticalViewSizeProperty);cc.Add(ScrollPattern.VerticalScrollPercentProperty);
       using(cc.Activate()){
        var nodes=(s.Pane==null?s.Document:s.Pane.ConversationScope()).FindAll(TreeScope.Subtree,new PropertyCondition(UI.IsScrollPatternAvailableProperty,true));
        foreach(UI n in nodes){
          Rect b=n.Cached.BoundingRectangle;if(b.IsEmpty||b.Height<90*s.Dpi||b.Width<100*s.Dpi)continue;
          if(s.Pane!=null&&(b.Left<s.Pane.Box.Left-6*s.Dpi||b.Right>s.Pane.Box.Right+6*s.Dpi||b.Right<s.BodyEnd-32*s.Dpi))continue;
          var p=((ScrollPattern)n.GetCachedPattern(ScrollPattern.Pattern)).Cached;if(!p.VerticallyScrollable)continue;
          result.Count++;
          double sc=b.Height*b.Width;
          if(b.Left>s.BodyX+80*s.Dpi||b.Right<s.BodyX+150*s.Dpi||sc<score)continue;
          result.Box=b;result.Node=n;result.Pattern=(ScrollPattern)n.GetCachedPattern(ScrollPattern.Pattern);result.View=p.VerticalViewSize;result.Percent=p.VerticalScrollPercent;score=sc;
        }
       }
     }catch{}
     return result;
   }
   public PageScroll WithPercent(double value){var copy=(PageScroll)MemberwiseClone();copy.Percent=value;return copy;}
   public PageScroll Reflow(double percent,double size){var p=WithPercent(percent);p.View=size;return p;}
   public double Distance(){return Node==null?0:Landing.Distance(Box.Height,View);}
   public bool Read(out double y,out double size,bool verifySize=true){
    y=Percent;size=View;
    if(Pattern==null)return false;
    try{var now=Pattern.Current;y=now.VerticalScrollPercent;if(verifySize)size=now.VerticalViewSize;return y>=0&&size>0&&size<=100;}catch{return false;}
   }
   public static double TopOf(Entry entry){
    if(entry==null||entry.Node==null)return double.NaN;
    try{var b=entry.Node.Current.BoundingRectangle;return b.IsEmpty||b.Height==0?double.NaN:b.Top;}catch{return double.NaN;}
   }
   public static MoveResult Jump(Outline view,Target item){
    var result=new MoveResult();var scan=view.Current;var t=item.Hit;
    if(scan==null||t==null||t.Node==null){result.Result="not-loaded";return result;}
    if(!Native.IsCodex(scan.Handle)||scan.Handle!=Native.GetForegroundWindow()){result.Result="not-current";return result;}
    try{
     if(scan.Pane!=null&&!scan.Pane.Matches()){result.Result="pane-changed";return result;}
     var key=Scan.Normalize(t.Node.Current.Name);
     if(key!=t.Key||(!item.Message&&key!=item.Key)){result.Result="changed-target";return result;}
     var v=scan.Scroll;
     double before=0,size=0;
     bool ready=v.Node!=null&&v.Pattern!=null&&v.Read(out before,out size);
     double y=TopOf(t);result.Top=y;
     var anchor=Landing.Y(scan);var top=anchor-Landing.Inset*scan.Dpi;
     if(!double.IsNaN(y)&&Math.Abs(y-anchor)<=Math.Max(1,scan.Dpi*.75)){result.Moved=true;result.Result="already-aligned";result.Final=y;return result;}
     // Decide before writing. Each user gesture can reach only one of these branches.
     if(ready&&!double.IsNaN(y)){
      var p=v.Pattern;
      if(before>=0&&size>0&&size<100&&v.Box.Height>100){
       double length=Landing.Distance(v.Box.Height,size);
       double aim=Landing.Percent(before,y,anchor,length);
       if(Math.Abs(before-aim)*length/100<.8){result.Result="edge";result.Moved=y>=top&&y<v.Box.Bottom;result.Final=y;return result;}
       if(Native.GetForegroundWindow()!=scan.Handle){result.Result="not-current";return result;}
       result.Issued=true;result.Result="percent";p.SetScrollPercent(ScrollPattern.NoScroll,aim);return result;
      }
     }
     object o;
     if(scan.Document!=null&&scan.Document.TryGetCurrentPattern(TextPattern.Pattern,out o)){
       var rng=((TextPattern)o).RangeFromChild(t.Node);if(rng!=null){
        if(Native.GetForegroundWindow()!=scan.Handle)return result;
        result.Issued=true;result.Result="text-range";rng.ScrollIntoView(true);return result;
       }
     }
     // ScrollItem can choose the bottom edge. Prefer keeping the user's
     // position over an unpredictable jump when there is no top alignment API.
     result.Result="not-scrollable";
    }catch(Exception ex){result.Result=ex.GetType().Name;}
    return result;
   }
 }
}
