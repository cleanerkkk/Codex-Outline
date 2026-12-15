using System;
using System.Threading;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Linq;

namespace SideRead {
 // Question identity and jump locations come from the local transcript and
 // the text the client exposes. No original navigation button is invoked.
 internal sealed class QuestionMap {
  Item[] cached;
  readonly Dictionary<int,double> locations=new Dictionary<int,double>();
  int width;double distance;
  public void Reset(){cached=null;locations.Clear();width=0;distance=0;}
  public static string Key(Item item){return Scan.Normalize((item.label??"").Replace("〔附图〕",""));}
  public static Entry[] Pair(Item[] data,List<Entry> rows,Scan scan){
   var found=new Entry[data.Length];
   var groups=new Dictionary<string,List<int>>(StringComparer.Ordinal);
   for(int n=0;n<data.Length;n++){
    if(data[n].role!="user")continue;
    var k=Key(data[n]);if(k.Length==0)continue;
    List<int> ids;if(!groups.TryGetValue(k,out ids))groups[k]=ids=new List<int>();ids.Add(n);
   }
   var nodes=rows.Where(x=>!x.Box.IsEmpty&&x.Box.Width>0&&x.Box.Height>0&&x.Level<1&&x.Key.Length>0).ToList();
   foreach(var group in groups){
    string key=group.Key;
    var candidates=nodes.Where(e=>e.Key==key).ToList();
    if(candidates.Count==0&&key.Length>=8){
      int n=Math.Min(14,key.Length);var prefix=key.Substring(0,n);
      if(groups.Keys.Any(k=>k!=key&&k.StartsWith(prefix,StringComparison.Ordinal)))continue;
      candidates=nodes.Where(e=>e.Key.Length>=n&&e.Key.StartsWith(prefix,StringComparison.Ordinal)&&
         (key.StartsWith(e.Key,StringComparison.Ordinal)||e.Key.StartsWith(key,StringComparison.Ordinal)||n==14)).ToList();
    }
    if(candidates.Count==0)continue;
    // Discard repeated parent/child representations of the same visible line.
    var unique=candidates.GroupBy(e=>(int)Math.Round(e.Box.Top/Math.Max(1,scan.Dpi*3)))
      .Select(g=>g.OrderBy(x=>Math.Abs(x.Key.Length-key.Length)).ThenBy(x=>x.Box.Height).First()).OrderBy(x=>x.Pos).ToList();
    if(unique.Count==group.Value.Count){
      for(int j=0;j<unique.Count;j++)found[group.Value[j]]=unique[j];continue;
    }
    if(group.Value.Count==1){
      var right=unique.Where(x=>x.Box.Left>scan.BodyX+55*scan.Dpi).ToList();
      if(right.Count==1)found[group.Value[0]]=right[0];
      else if(right.Count==0&&unique.Count>1&&unique.Last().Box.Top-unique.First().Box.Top<scan.Dpi*22)found[group.Value[0]]=unique[0];
    }
   }
   return found;
  }
  public void Observe(Outline view){
   if(!view.Bound||view.Current==null)return;
   var s=view.Current;var v=s.Scroll;
   double d=v.Distance();
   if(!Object.ReferenceEquals(view.Data,cached)||Math.Abs(s.EditWidth-width)>4*s.Dpi||Math.Abs(d-distance)>Math.Max(72*s.Dpi,d*.035)){
     cached=view.Data;width=s.EditWidth;distance=d;locations.Clear();
   }
   if(v.Node==null||d<=0||v.Percent<0)return;
   foreach(var q in view.Questions){
     if(q.Hit==null||q.Hit.Box.IsEmpty)continue;
     double value=v.Percent/100*d+q.Hit.Box.Top-Landing.Y(s);
     if(value>=-100*s.Dpi&&value<d+v.Box.Height)
        locations[q.Index]=Math.Max(0,Math.Min(1,value/d));
   }
  }
  public void Reflow(double pivot,double growth,Scan s){
    double after=s.Scroll.Distance();
    if(after<=0||distance<=0){locations.Clear();distance=after;return;}
    foreach(int i in locations.Keys.ToArray()){
      double offset=locations[i]*distance;
      locations[i]=Math.Max(0,Math.Min(1,(offset+(offset>pivot?growth:0))/after));
    }
    distance=after;
  }
  internal static double Estimate(Item[] data,int target,Dictionary<int,double> known){
   double exact;
   if(target==0)return 0;
   if(known.TryGetValue(target,out exact))return exact;
   double[] rows=new double[data.Length+1];
   for(int i=0;i<data.Length;i++)rows[i+1]=rows[i]+Math.Max(1,data[i].units);
   int a=0,b=data.Length;double lo=0,hi=1;
   foreach(var p in known){
    if(p.Key<target&&p.Key>=a){a=p.Key;lo=p.Value;}
    if(p.Key>target&&p.Key<b){b=p.Key;hi=p.Value;}
   }
   if(hi<lo)return Double.NaN;
   return lo+(hi-lo)*(rows[target]-rows[a])/Math.Max(1,rows[b]-rows[a]);
  }
  static bool ScanReady(Outline view){return view.Current!=null&&view.Current.SamePage();}
  public MoveResult Jump(Outline view,Target item,Func<bool> valid){
    var result=new MoveResult{Result="not-loaded"};
    if(!item.Question||!view.Bound||!item.Message||item.Index<0||item.Index>=view.Data.Length)return result;
    if(!valid())return result;
    // A mounted target always uses one direct scroll, just like a heading.
    if(item.Hit!=null&&item.Hit.Node!=null&&ScanReady(view)){
      var direct=PageScroll.Jump(view,item);
      if(direct.Issued||direct.Moved||direct.Result=="not-current")return direct;
    }
    var scan=view.Current;var v=scan.Scroll;
    if(v.Pattern==null||v.Distance()<=0||!scan.SamePage()||!valid())return result;
    var index=Key(view.Data[item.Index]);
    if(item.Index!=0 && (index.Length==0||view.Data.Count(x=>x.role=="user"&&Key(x)==index)!=1))return result;
    try{
      var known=Object.ReferenceEquals(view.Data,cached)?locations:new Dictionary<int,double>();
      double point=Estimate(view.Data,item.Index,known);
      if(Double.IsNaN(point)||point<0||point>1)return result;
      bool measured=known.ContainsKey(item.Index)||item.Index==0;
      double pc,vs;
      if(!v.Read(out pc,out vs)||!valid())return result;
      // Jump to the start or a previously measured question without a second move.
      // When a question has never been mounted, allow one page-in, then align its
      // verified text once. Stop if the reader moved or changed chat in between.
      if(Math.Abs(pc-point*100)>.01)v.Pattern.SetScrollPercent(ScrollPattern.NoScroll,100*point);
      if(measured)return new MoveResult{Result=item.Index==0?"first":"cached",Moved=true};
      for(int pass=0;pass<5;pass++){
        Thread.Sleep(pass==0?26:24);
        if(!valid())return result;
        double observed,extent;
        if(v.Read(out observed,out extent)&&Math.Abs(observed-point*100)<Math.Max(.02,extent*.08))break;
      }
      if(!valid()||!scan.SamePage())return result;
      double arrived,size;if(!v.Read(out arrived,out size)||Math.Abs(arrived-point*100)>Math.Max(.6,size*.58))return result;
      var now=Scan.Capture(scan.Handle);
      if(now.Result!="ok"||!valid()||now.Labels.Count<2||!now.Labels.Take(2).SequenceEqual(scan.Labels.Take(2)))return result;
      if(!now.Scroll.Read(out pc,out vs)||Math.Abs(pc-arrived)>Math.Max(.04,vs*.12))return result;
      var rows=now.Elements.Where(e=>!e.Box.IsEmpty&&e.Box.Right>=now.BodyX-35*now.Dpi&&e.Box.Left<now.BodyEnd+16*now.Dpi).ToList();
      var actual=Pair(view.Data,rows,now)[item.Index];
      if(actual==null||!valid()||!now.SamePage())return result;
      var target=new Target(item.Name,actual,0,true){Index=item.Index,Question=true,Message=true};
      var aligned=PageScroll.Jump(new Outline{Current=now},target);
      if(aligned.Issued||aligned.Moved)item.Hit=actual;
      aligned.Result="loaded-"+aligned.Result;
      return aligned;
    }catch(Exception e){result.Result=e.GetType().Name;return result;}
  }
 }
}
