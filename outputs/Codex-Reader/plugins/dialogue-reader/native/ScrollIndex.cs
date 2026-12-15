using System;
using System.Collections.Generic;
namespace SideRead {
 // The coordinates refer to the existing snapshot. Moving the viewport
 // changes one scalar; the heading offsets remain in document order.
 internal sealed class ScrollIndex {
   readonly double[] starts;
   readonly int[] ids;
   readonly double end;
   ScrollIndex(double[] y,int[] indices,double limit){starts=y;ids=indices;end=limit;}
   public static ScrollIndex Build(Outline layout){
    if(layout==null||layout.Current==null||!layout.Valid||!layout.Bound||
       layout.Active<0||layout.Heads.Count==0)return null;
    var s=layout.Current;
    var line=s.Scroll.Node==null?s.Frame.T+147*s.Dpi:s.Scroll.Box.Top+65*s.Dpi;
    var starts=new double[layout.Heads.Count];var ids=new int[starts.Length];int count=0;
    for(int i=0;i<starts.Length;i++){
      var p=layout.Heads[i].Hit;
      if(p==null)continue;
      // Match by source order, also when coordinates changed after a widget resize.
      var e=Find(s,p);if(e==null||e.Box.IsEmpty||e.Box.Height<=0)continue;
      double y=e.Box.Top-line;
      if(double.IsNaN(y)||double.IsInfinity(y)||(count>0&&y<=starts[count-1]+2*s.Dpi))continue;
      ids[count]=i;starts[count++]=y;
    }
    if(count==0)return null;
    double upper=starts[count-1]+Math.Max(60*s.Dpi,s.Frame.Height*.3);
    if(ids[count-1]==starts.Length-1){
     if(layout.Active==layout.List.Count-1)upper=Double.PositiveInfinity;
     else {
      var next=layout.List[layout.Active+1].Hit;
      var e=next==null?null:Find(s,next);
      if(e!=null&&!e.Box.IsEmpty&&e.Box.Top-line>starts[count-1])upper=e.Box.Top-line-20*s.Dpi;
     }
    }else upper=starts[count-1]+1;
    if(count!=starts.Length){Array.Resize(ref starts,count);Array.Resize(ref ids,count);}
    return new ScrollIndex(starts,ids,upper);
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
     // Older headings may have been virtualized. Use the remaining measured
     // intervals, but never extend a chapter across an unmeasured gap.
     if(lo+1<ids.Length&&ids[lo+1]!=ids[lo]+1&&y>starts[lo])return false;
     result=ids[lo];return true;
   }
 }
}
