using System;
using System.Collections.Generic;
namespace SideRead {
 // The coordinates refer to the existing snapshot. Moving the viewport
 // changes one scalar; the heading offsets remain in document order.
 internal sealed class ScrollIndex {
   readonly double[] starts;
   readonly double end;
   ScrollIndex(double[] y,double limit){starts=y;end=limit;}
   public static ScrollIndex Build(Outline layout){
    if(layout==null||layout.Current==null||!layout.Valid||!layout.Bound||
       layout.Active<0||layout.Heads.Count==0)return null;
    var s=layout.Current;
    var line=s.Scroll.Node==null?s.Frame.T+147*s.Dpi:s.Scroll.Box.Top+65*s.Dpi;
    var starts=new double[layout.Heads.Count];int count=0;
    for(int i=0;i<starts.Length;i++){
      var p=layout.Heads[i].Hit;
      if(p==null)break;
      // Match by source order, also when coordinates changed after a widget resize.
      var e=Find(s,p);if(e==null||e.Box.IsEmpty||e.Box.Height<=0)break;
      double y=e.Box.Top-line;
      if(double.IsNaN(y)||double.IsInfinity(y)||(count>0&&y<=starts[count-1]+2*s.Dpi))break;
      starts[count++]=y;
    }
    if(count==0)return null;
    double upper=starts[count-1]+Math.Max(60*s.Dpi,s.Frame.Height*.3);
    if(count==starts.Length){
     if(layout.Active==layout.List.Count-1)upper=Double.PositiveInfinity;
     else {
      var next=layout.List[layout.Active+1].Hit;
      var e=next==null?null:Find(s,next);
      if(e!=null&&!e.Box.IsEmpty&&e.Box.Top-line>starts[count-1])upper=e.Box.Top-line-20*s.Dpi;
     }
    }
    if(count!=starts.Length)Array.Resize(ref starts,count);
    return new ScrollIndex(starts,upper);
   }
   static Entry Find(Scan s,Entry hit){
     var rows=s.Elements;int lo=0,hi=rows.Count-1;
     while(lo<=hi){
       int m=(lo+hi)>>1;
       if(rows[m].Pos==hit.Pos)return rows[m].Key==hit.Key?rows[m]:null;
       if(rows[m].Pos<hit.Pos)lo=m+1;else hi=m-1;
     }
     return null;
   }
   public bool TryFind(double shift,int previous,out int result){
     double y=-shift;
     result=-1;
     if(y<starts[0]||y>=end||double.IsNaN(y))return false;
     int lo=0,hi=starts.Length;
     while(lo+1<hi){int m=(lo+hi)>>1;if(starts[m]<=y)lo=m;else hi=m;}
     result=lo;return true;
   }
 }
}
