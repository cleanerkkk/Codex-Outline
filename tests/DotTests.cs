using System;
using System.Windows;
namespace SideRead {
 class DotTests {
   static int n;
   static void Check(bool condition,string label){n++;if(!condition)throw new Exception(label);}
   static void Main(){
     var s=new Scan{
       Frame=new Native.R{L=0,T=0,Rt=3840,B=2064},Dpi=2,MainX=0,BodyX=1516,BodyEnd=2831,SideEnd=580,
       EditX=1556,EditWidth=1237,EditY=1952,EditHeight=72,Result="ok"
     };
     s.Scroll.Box=new Rect(581,164,3259,1900);
     var items=new[]{
       new Item{id="one",role="user",label="原问题",heads=new Chapter[0],cues=new Cue[0]},
       new Item{id="two",role="assistant",label="回答",heads=new[]{new Chapter{title="旧标题",level=2}},cues=new Cue[0]}
     };
     s.Labels.Add("ChatGPT");s.Labels.Add("Dot");s.Labels.Add("其他对话");
     s.Elements.Add(new Entry{Text="旧标题",Key=Scan.Normalize("旧标题"),Visible=true,Level=2,Box=new Rect(1520,300,280,50)});
     foreach(var name in new[]{"Dot","dot"," Dot  ","Ｄｏｔ","DOT","Dot - ChatGPT","Codex — Dot","\u200bDot\ufeff"}){
       s.Labels[1]=name;
       Check(s.InDot,"active document");
       var v=Outline.Create(s,items,1,true);
       Check(!v.Valid&&!v.OfferList&&v.Heads.Count==0&&v.List.Count==0,"ignore even a stale exact thread");
       Check(!RailLayout.Calculate(s,30).Visible,"no fallback rail");
     }
     foreach(var name in new[]{"使用 Dot 时出现问题","Dot 目录","DOT product","dotnet","Windows 版 Codex","普通对话","与 Dot 一起工作"}){
       s.Labels[1]=name;s.Labels[2]="Dot";
       var v=Outline.Create(s,items,1,true);
       Check(!s.InDot&&v.Bound&&v.OfferList,"not a Dot page: "+name);
     }
     var b=new ThreadBinding();
     var old=new MessageIndex{binding=b.Reset(),serial=1,matched=true,items=items};
     Check(b.Accept(old)&&b.Current.items.Length==2,"bind first thread");
     for(int i=0;i<100;i++){
       int suspended=b.Reset();
       Check(b.Current.items.Length==0&&!b.Current.matched,"drop old items synchronously");
       Check(!b.Accept(old),"late result after Dot");
       var next=b.Reset();
       Check(!b.Accept(new MessageIndex{binding=suspended,matched=true,items=items}),"out-of-order during restore");
       Check(!b.Accept(new MessageIndex{binding=next,matched=false,items=items}),"unverified content");
       old=new MessageIndex{binding=next,serial=i+2,matched=true,items=items};
       Check(b.Accept(old),"verified chat can return");
     }
     Console.WriteLine("PASS "+n+" Dot identification, same-geometry, delayed response and re-entry checks.");
   }
 }
}
