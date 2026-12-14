using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using SideRead;
class RailTests {
 static int checks=0;
 static void Check(bool condition,string text){checks++;if(!condition){Console.Error.WriteLine("FAIL: "+text);Environment.Exit(1);}}
 static Scan Fixture(int n,float scale,bool host,int origin=0,bool leftOpen=true){
    Func<double,int> px=x=>(int)Math.Round(x*scale);
    int edge=origin+px(leftOpen?330:0);
    var frame=new Native.R{L=origin,T=-190,Rt=origin+px(1920),B=-190+px(1020)};
    var s=new Scan{Dpi=scale,Frame=frame,MainX=origin,SideEnd=edge,BodyX=edge+px(405),BodyEnd=edge+px(1105),Result="ok",EditY=frame.B-px(126)};
    s.Scroll.Box=new Rect(edge,frame.T+px(82),px(1440),px(938));
    if(host){int h=px(Math.Min(760,n*10));s.MarkerBounds=new Rect(edge+px(16),frame.T+px(91),px(36),h);s.NativeNavCount=n;}
    return s;
 }
 static Item U(int q){return new Item{label="问题内容第 "+q+" 条，单独保存原文",role="user",heads=new Chapter[0],cues=new Cue[0]};}
 static Item A(int n){return new Item{label="回答"+n,role="assistant",heads=new []{new Chapter{title="标题"+n,level=2}},cues=new Cue[0]};}
 static void Main(){
  foreach(float zoom in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f})
  foreach(int count in new[]{1,2,3,4,5,10,23,42,52,81,155,530})
  foreach(bool native in new[]{false,true})foreach(bool left in new[]{false,true})foreach(var origin in new[]{-3840,0}){
    var s=Fixture(count,zoom,native,origin,left);
    var items=Enumerable.Range(1,count).SelectMany(x=>new[]{U(x),A(x)}).ToArray();
    var o=Outline.Create(s,items,1,true);
    var r=o.Rail;
    Check(o.Valid&&o.OfferList,"always show question index");
    Check(o.Questions.Count==count&&r.Count==count,"one mark per question");
    Check(r.Bounds.Left>=s.Scroll.Box.Left,"history sidebar must remain uncovered");
    Check(r.Bounds.Right<s.BodyX,"body must remain uncovered");
    Check(!o.HasTitleSpace||o.X>r.Bounds.Right&&o.X+o.Width<s.BodyX,"title column must remain separate");
    Check(!native||r.CoversHost,"cover every host marker");
    Check(r.Bounds.Bottom<=s.Frame.B&&r.Bounds.Top>=s.Scroll.Box.Top,"inside page");
    for(int i=0;i<count;i++){
      int first=r.Follow(0,i),y=r.RowY(i-first);
      Check(y>0&&y<r.Bounds.Height&&r.IndexAt(y,first,0)==i,"reachable "+i+" / "+count);
      Check(o.Questions[i].Name==U(i+1).label,"hover preview and target agree");
    }
    Check(r.IndexAt(r.Bounds.Height,0,0)==-1,"invalid edge click ignored");
  }
  var tiny=Fixture(10,2,true);tiny.BodyX=tiny.SideEnd+175;
  var narrow=Outline.Create(tiny,new[]{U(1),A(1)},0,true);
  Check(narrow.OfferList&&!narrow.HasTitleSpace,"narrow margin still has questions");
  tiny.BodyX=tiny.SideEnd+28;
  Check(!Outline.Create(tiny,new[]{U(1)},0,true).Valid,"no overlay if only content fits");
  var d=Fixture(4,2,true);
  var qs=new[]{U(1),U(2),U(3),A(1),U(4)};
  var o2=Outline.Create(d,qs,3,true);
  Check(o2.Questions.Count==4&&o2.CurrentQuestion==2,"consecutive user posts");
  Check(!Outline.Create(d,qs,-1,false).OfferList,"unknown chat must not expose private questions");
  Console.WriteLine("PASS "+checks+" checks across 672 layouts, 1-530 questions; native on/off, 100%-300% zoom, history open/closed, different monitors.");
 }
}
