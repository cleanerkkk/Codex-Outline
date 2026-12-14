using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;
using System.Windows;
using SideRead;
class SelectionTests {
 static int checks;
 static void Test(bool condition,string msg){checks++;if(!condition){Console.WriteLine("Failed "+msg);Environment.Exit(1);}}
 static Item Q(string s,double u=5){return new Item{role="user",label=s,heads=new Chapter[0],cues=new Cue[0],units=u};}
 static Item A(string s,double u){return new Item{role="assistant",label=s,heads=new[]{new Chapter{title=s,level=2}},cues=new Cue[0],units=u};}
 static Entry E(string t,int y,int n){return new Entry{Pos=n,Text=t,Key=Scan.Normalize(t),Box=new Rect(1590,y,300,30),Visible=y>=0&&y<1600};}
 static void Main(){
  var s=new Scan{Dpi=2,MainX=0,SideEnd=686,BodyX=1458,BodyEnd=2900,EditWidth=1425,EditY=1790,Frame=new Native.R{L=0,Rt=3840,T=0,B=2064},Result="ok",MarkerBounds=new Rect(613,1074,72,80),NativeNavCount=4};
  s.Scroll.Box=new Rect(580,164,3260,1900);
  s.ContentControls.Add(new Rect(1460,547,1200,650));s.ContentControls.Add(new Rect(1530,618,150,45));
  s.Elements.Add(E("上文不会移动",431,2));s.Elements.Add(E("下面的文章内容",1490,3));
  Test(s.IsControl(1580,628)&&!s.IsControl(1590,405),"widget bounds");
  foreach(var t in new[]{ControlType.Menu,ControlType.MenuItem,ControlType.ComboBox,ControlType.DataGrid,ControlType.DataItem,ControlType.Table,ControlType.ListItem})Test(Annotation.IsOrdinaryControl(t),"cell or dropdown");
  var toc=new System.Drawing.Rectangle(860,400,510,1000);
  Test(!Annotation.Near(toc,new Rect(2020,691,300,26),2,true),"selection in content");
  Test(Annotation.Near(toc,new Rect(1350,685,300,113),2,false),"annotation overlaps");
  Test(!Annotation.Near(toc,new Rect(2034,685,240,112),2,false),"far input editor");
  var original=new List<int>{431,1490};var current=s;
  for(int i=0;i<72;i++){
   int direction=(i%4==2?1:i%4==3?-1:0);
   double shift=direction*158;
   current=current.Shift(0,current.ContentControls[0].Bottom-1,shift);
   Test(current.Elements[0].Box.Top==original[0],"title above widget stable");
   Test(current.Elements[1].Box.Top==original[1]+(i%4==2?158:0),"following title remeasured");
   Test(current.ContentControls[1].Top==618&&current.ContentControls[0].Top==547,"dropdown stable");
  }
  var rows=new[]{Q("例子一"),A("答案1",100),Q("例子二"),A("答案2",250),Q("例子三"),A("答案3",10),Q("例子四"),A("答案4",110)};
  var map=QuestionMap.Pair(rows,new List<Entry>{E("例子三",1400,1),E("例子四",2010,2)},s);
  Test(map[0]==null&&map[2]==null&&map[4].Pos==1&&map[6].Pos==2,"never substitute a different prompt");
  var anchors=new Dictionary<int,double>{{4,.72},{6,.84}};
  Test(QuestionMap.Estimate(rows,0,anchors)==0,"first question");
  var mid=QuestionMap.Estimate(rows,2,anchors);
  Test(mid>0&&mid<.72,"middle bridge");
  Test(QuestionMap.Estimate(rows,4,anchors)==.72,"previously measured location");
  var duplicates=new[]{Q("继续"),Q("继续"),Q("下个问题")};
  var assigned=QuestionMap.Pair(duplicates,new List<Entry>{E("继续",530,1),E("继续",700,2),E("下个问题",1000,3)},s);
  Test(assigned[0].Pos==1&&assigned[1].Pos==2,"duplicate prompt ordering");
  var none=QuestionMap.Pair(duplicates,new List<Entry>{E("继续",500,1)},s);Test(none[0]==null&&none[1]==null,"do not guess duplicate");
  var layout=Outline.Create(s,rows,-1,true);
  Test(layout.OfferList&&layout.Rail.CoversHost&&layout.Questions.Count==4,"current table layout");
  Test(layout.Rail.Bounds.Contains(613,1074)&&layout.Rail.Bounds.Contains(684,1153),"covers first and last");
  Test(layout.X>layout.Rail.Bounds.Right&&layout.X+layout.Width<s.BodyX,"separate headings");
  Console.WriteLine("PASS "+checks+" widget, editor, anchor and real-size layer checks");
 }
}
