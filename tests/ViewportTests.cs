using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Rect=System.Windows.Rect;
namespace SideRead {
 class ViewportTests {
   static int n;
   static void Need(bool ok,string msg){n++;if(!ok)throw new Exception(msg);}
   static Item Question(){return new Item{label="示例问题",role="user",id="q",heads=new Chapter[0],cues=new Cue[0]};}
   static Item Answer(){return new Item{label="示例回答",role="assistant",id="a",heads=new[]{new Chapter{title="章节",level=2}},cues=new Cue[0]};}
   static readonly Item[] items={Question(),Answer()};
   static Scan Measured(Rect viewport,Rect field){
     var s=new Scan{Dpi=2,MainX=0,MainWidth=3840,SideEnd=0,Frame=new Native.R{L=0,T=0,Rt=3840,B=2064},Result="ok",
        EditX=(int)field.Left,EditY=(int)field.Top,EditWidth=(int)field.Width,EditHeight=(int)field.Height,BodyX=(int)field.Left-40,BodyEnd=(int)field.Right+38};
     s.Scroll.Box=viewport;s.Pane=new ChatViewport{Box=viewport,Field=field,Scale=2};
     return s;
   }
   static void Regression(){
     var prompt=Question();prompt.id="q2";prompt.pending=true;
     var latest=items.Concat(new[]{prompt}).ToArray();
     Need(Outline.AppendedPrompt(items,latest),"new prompt after existing answer");
     Need(!Outline.AppendedPrompt(items,items),"same data");
     var other=Question();other.id="different";
     Need(!Outline.AppendedPrompt(items,new[]{other,items[1],prompt}),"different thread");
     Need(!Outline.AppendedPrompt(items,new[]{items[0],items[1],Answer(),prompt}),"new headings require measurement");
     var wide=Measured(new Rect(581,164,3259,1900),new Rect(1498,1864,1425,80));
     var split=Measured(new Rect(581,164,950,1900),new Rect(637,1864,838,80));
     var full=Outline.Create(wide,items,0,true);
     Need(full.HasTitleSpace&&full.OfferList,"normal chat");
     Need(full.X>=wide.Scroll.Box.Left&&full.X+full.Width<=wide.BodyX,"chat gutter");
     Need(split.Pane.BlockReason(split.Frame)==ChatViewport.Panel,"real split");
     var hidden=Outline.Create(split,items,0,true);
     Need(!hidden.Valid&&!hidden.HasTitleSpace&&!hidden.OfferList,"no overlay in side view");
     // Reproduce the old bug even if the left history and right tabs have no accessible labels.
     split.Pane=null;
     var clipped=Outline.Create(split,items,0,true);
     Need(!clipped.Valid&&!clipped.OfferList&&!clipped.HasTitleSpace,"viewport edge alone protects the text");
     var empty=Measured(new Rect(581,164,950,1900),new Rect(637,1864,838,80));empty.Frame.Rt=1531;
     Need(empty.Pane.BlockReason(empty.Frame)==ChatViewport.Narrow,"plain narrow window");
     var watch=new LayoutPause();
     watch.Park(wide.Pane,"resizing");
     for(int t=0;t<20;t++)Need(!watch.Ready(new Rect(581,164,950+t*36,1900),wide.Frame,t*50),"no flicker during drag");
     Need(watch.Ready(wide.Pane.Box,wide.Frame,1110),"original extent restores immediately");
     watch.Park(wide.Pane,"resizing");
     var reshaped=new Rect(730,164,3110,1900);
     Need(!watch.Ready(reshaped,wide.Frame,1130),"wait for different layout");
     Need(!watch.Ready(reshaped,wide.Frame,1170),"still settling");
     Need(watch.Ready(reshaped,wide.Frame,1230),"restore after resize");
     watch.Clear();Need(!watch.Active,"unlock");
     watch.Park(empty.Pane,ChatViewport.Narrow);
     Need(!watch.Ready(empty.Pane.Box,empty.Frame,1000),"do not rescan a stable narrow chat");
     Need(watch.Ready(Rect.Empty,empty.Frame,2000),"recover from destroyed provider without waiting for a timeout");
     Need(!ChatViewport.EnclosesChat(new Rect(580,72,3260,1992),empty.Pane.Field,wide.Frame,2),"not the whole multi-pane workspace");
     Need(ChatViewport.EnclosesChat(wide.Pane.Box,wide.Pane.Field,wide.Frame,2),"composer parent");
     Need(!ChatViewport.EnclosesChat(new Rect(1474,1754,1473,278),wide.Pane.Field,wide.Frame,2),"not just the composer");
   }
   static void DPI(int origin,float z){
     Func<int,int> p=x=>(int)Math.Round(x*z);
     var frame=new Native.R{L=origin,T=-p(90),Rt=origin+p(1920),B=p(942)};
     foreach(int history in new[]{0,290,355})foreach(int aside in new[]{0,240,600,880,1080}){
       int width=1920-history-aside;
       int fieldWidth=Math.Min(713,width-56);
       var box=new Rect(origin+p(history),frame.T+p(82),p(width),p(950));
       var field=new Rect(origin+p(history+(width-fieldWidth)/2),frame.T+p(932),p(fieldWidth),p(40));
       var pane=new ChatViewport{Box=box,Field=field,Scale=z};
       Need(ChatViewport.IsComposerCandidate(field,frame,z)&&ChatViewport.EnclosesChat(box,field,frame,z),"scaled chat");
       Need((pane.BlockReason(frame)==ChatViewport.Panel)==(aside>0),"history is not preview");
       var s=new Scan{Frame=frame,Pane=pane,Dpi=z,BodyX=(int)field.Left-p(20),BodyEnd=(int)field.Right+p(19),SideEnd=origin,
         MainX=origin,EditY=(int)field.Top,EditWidth=(int)field.Width,Result="ok"};
       var layout=Outline.Create(s,items,0,true);
       Need(aside==0?layout.OfferList&&layout.HasTitleSpace:!layout.Valid&&!layout.OfferList&&!layout.HasTitleSpace,"split vs normal");
       if(aside!=0)continue;
       var bounds=Placement.Area(layout,new Rectangle(frame.L,frame.T,frame.Width,frame.Height));
       Need(bounds.Left>=(int)box.Left&&bounds.Right<=(int)box.Right,"drag stays inside");
       Need(layout.X>layout.Rail.Bounds.Right&&layout.X+layout.Width<s.BodyX,"independent columns");
     }
   }
   static void SparseIndex(){
     var s=Measured(new Rect(581,164,3259,1900),new Rect(1498,1864,1425,80));
     var layout=new Outline{Active=0,Bound=true,Valid=true,Current=s};
     layout.List.Add(new Target("answer",null,0,true));
     for(int i=0;i<12;i++){
        Entry e=null;
        if(i>=3&&i!=7){
          e=new Entry{Key="heading"+i,Pos=i,Box=new Rect(1550,s.Frame.T+147*s.Dpi+600*(i-5),380,44)};
          s.Elements.Add(e);
        }
        layout.Heads.Add(new Target("heading"+i,e,0,i==5){Index=i});
     }
     var index=ScrollIndex.Build(layout);int selected;
     Need(index!=null,"offscreen prefix");
     for(int i=3;i<12;i++){
       double delta=-600*(i-5)-13;
       if(i==6||i==7)Need(!index.TryFind(delta,4,out selected),"no guess inside missing range");
       else Need(index.TryFind(delta,4,out selected)&&selected==i,"correct original index");
     }
     Need(!index.TryFind(1800,3,out selected),"missing top");
     Need(index.TryFind(0,4,out selected)&&selected==5,"exact boundary");
   }
   static void Main(){
     Regression();SparseIndex();
     foreach(var origin in new[]{-6200,0,1280})foreach(float z in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f})DPI(origin,z);
     Console.WriteLine("PASS "+n+" Codex viewport, divider, restoration, DPI and partial heading index checks.");
   }
 }
}
