using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
namespace SideRead {
 class NavigateBench{
   static int sum=0;
   static Item Message(string id,bool question){
    return new Item{id=id,role=question?"user":"assistant",label=(question?"示例提问":"示例回答")+id,
      heads=question?new Chapter[0]:Enumerable.Range(0,29).Select(k=>new Chapter{title="示例章节"+id+"主题"+k.ToString("D3"),level=2}).ToArray(),
      cues=new Cue[0]};
   }
   static int Step(Outline layout,ScrollIndex index,int i,out bool fast) {
     int h=8+i%18;
     double delta= -((h-8)*525+72+(i%12)*14);
     int active=-1;
     fast=index!=null&&index.TryFind(delta,layout.Heads.Count>0?layout.Heads.Count-1:-1,out active);
     if(!fast){
       var updated=Outline.Create(layout.Current.Shift(delta),layout.Data,layout.Active,true);
       active=updated.Heads.FindIndex(q=>q.Selected);
     }
     if(active!=h)throw new Exception("Expected "+h+" got "+active);
     return active;
   }
   static void Main(){
    var s=new Scan{Dpi=2,Result="ok",Frame=new Native.R{L=0,T=0,Rt=3840,B=2064},MainX=0,SideEnd=685,BodyX=1458,BodyEnd=2961,EditWidth=1425,EditY=1864};
    s.Scroll.Box=new Rect(581,164,3259,1900);
    var data=Enumerable.Range(0,18).Select(k=>Message(k.ToString("D2"),k%2==0)).ToArray();
    int n=0;
    for(int i=6;i<29;i++){
      for(int j=0;j<12;j++){
        double y=294+(i-8)*525+j*40;
        string text=j==0?data[17].heads[i].title:"示例内容段落"+i+"索引"+j;
        s.Elements.Add(new Entry{Key=Scan.Normalize(text),Text=text,Level=j==0?2:0,Pos=n++,Box=new Rect(1488,y,706,35),Visible=y>150&&y<1810});
      }
    }
    var o=Outline.Create(s,data,17,true);
    if(o.Heads.Count!=29||o.Heads[0].Hit!=null||o.Heads[8].Hit==null)throw new Exception("Unexpected fixture");
    var idx=ScrollIndex.Build(o);
    bool fast;
    for(int i=0;i<64;i++)sum+=Step(o,idx,i,out fast);
    // Before sparse indexing, a missing first heading forced a full fallback
    // at each step. Compare the same lookup inputs, excluding UIA and paint.
    int rounds=7,count=360;
    foreach(bool useCache in new[]{false,true}){
      var engine=useCache?idx:null;
      int hits=0;sum=0;
      for(int i=0;i<64;i++)Step(o,engine,i,out fast);
      var elapsed=new double[rounds];
      for(int k=0;k<rounds;k++){
        var timer=Stopwatch.StartNew();
        for(int i=0;i<count;i++){sum+=Step(o,engine,i,out fast); if(fast)hits++;}
        elapsed[k]=timer.Elapsed.TotalMilliseconds;
      }
      Array.Sort(elapsed);
      if(useCache&&hits!=rounds*count)throw new Exception("Partial index unexpectedly missed a measured interval");
      Console.WriteLine("{0}: 7 x 360 positions, median {1:F5} ms per batch, {2} cached, checksum {3}.",useCache?"Indexed":"Fallback",elapsed[rounds/2],hits,sum);
    }
   }
 }
}
