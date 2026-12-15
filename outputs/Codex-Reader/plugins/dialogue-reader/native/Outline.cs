using System;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using Rect=System.Windows.Rect;

namespace SideRead {
public class Cue {public string text;public int h;}
public class Chapter {public string title;public int level;}
public class Item {public bool pending;public double units;public string id,role,label;public Chapter[] heads;public Cue[] cues;}
class Target{
 public string Name,Key;public int Level,Index;public Entry Hit;public bool Question,Selected,Message;
 public Target(string label,Entry x,int level,bool selected){Name=label;Key=Scan.Normalize(label);Hit=x;Level=level;Selected=selected;}
}
class Mark {
 public int Number,Header,Score;
 public Entry Row;
}
class Outline {
 public List<Target> Heads=new List<Target>(),List=new List<Target>();
 public List<Target> Questions{get{if(cachedQuestions==null)cachedQuestions=List.Where(t=>t.Question).ToList();return cachedQuestions;}}
 List<Target> cachedQuestions;
 public int CurrentQuestion{get{
  var qs=Questions;
  int active=qs.FindLastIndex(v=>v.Index<=Active);return active<0?0:active;
 }}
 public int X,Y,Width,Height,Active=-1;public float Zoom;public Item[] Data;public int Article=-1;
 public bool Bound,Valid;public Scan Current;
 public RailLayout Rail=new RailLayout();
 public bool OfferList{get{return Bound&&Rail.Visible;}}
 public bool HasTitleSpace{get{return Width>0&&Height>0;}}
 static bool Same(string a,string b){
  if(string.IsNullOrEmpty(a)||string.IsNullOrEmpty(b))return false;
  return a==b||(Math.Min(a.Length,b.Length)>=7&&(a.StartsWith(b,StringComparison.Ordinal)||b.StartsWith(a,StringComparison.Ordinal)));
 }
 static bool Near(string a,string b){return Same(a,b)||Math.Min(a.Length,b.Length)>=9&&(a.Contains(b)||b.Contains(a));}
 static Entry Find(List<Entry> candidates,string key,int near=-1,int min=-1){
   if(key.Length==0)return null;
   var hits=candidates.Where(e=>e.Pos>=min&&Same(e.Key,key)).OrderByDescending(e=>e.Level>0).ThenByDescending(e=>e.Key==key).ThenBy(e=>near<0?e.Pos:Math.Abs(e.Pos-near));
   return hits.FirstOrDefault();
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Item[],Dictionary<string,List<Mark>>> cueIndex=
  new System.Runtime.CompilerServices.ConditionalWeakTable<Item[],Dictionary<string,List<Mark>>>();
 static Dictionary<string,List<Mark>> IndexText(Item[] data) {
   var keys=new Dictionary<string,List<Mark>>(StringComparer.Ordinal);
   Action<string,int,int,int> add=(str,n,h,score)=>{
      var k=Scan.Normalize(str);if(k.Length<1)return;
      string id=k.Substring(0,Math.Min(6,k.Length)); List<Mark> lines;
      if(!keys.TryGetValue(id,out lines)){lines=new List<Mark>();keys[id]=lines;}
      lines.Add(new Mark{Number=n,Header=h,Score=score,Row=new Entry{Key=k}});
   };
   for(int i=0;i<data.Length;i++){
    var it=data[i];add(it.label,i,-1,it.role=="user"?23:20);
    for(int j=0;j<it.heads.Length;j++)add(it.heads[j].title,i,j,70);
    foreach(var cue in it.cues)add(cue.text,i,cue.h,16);
   }
   return keys;
 }
 static List<Mark> Marks(List<Entry> visible, Item[] data) {
   var matches=new List<Mark>();
   var keys=cueIndex.GetValue(data,IndexText);
   foreach(var x in visible){
    List<Mark> results;
    if(!keys.TryGetValue(x.Key.Substring(0,Math.Min(6,x.Key.Length)),out results))continue;
    var valid=results.Where(e=>Near(e.Row.Key,x.Key)).ToList();
    if(x.Level>0){var exact=valid.Where(e=>e.Score>=70&&e.Row.Key==x.Key).ToList();if(exact.Count>0)valid=exact;}
    if(valid.Select(z=>z.Number).Distinct().Count()>1)continue;
    foreach(var e in valid){
     if(e.Row.Key.Length<5&&e.Row.Key!=x.Key)continue;
     matches.Add(new Mark{Number=e.Number,Header=e.Header,Score=e.Score+Math.Min(x.Key.Length,38),Row=x});
    }
   }
   return matches;
 }
 internal static bool Waiting(Item[] data){
   return data!=null&&data.Length>0&&data[data.Length-1].pending&&data[data.Length-1].role=="user";
 }
 internal static bool AppendedPrompt(Item[] previous,Item[] current){
   if(previous==null||previous.Length==0||!Waiting(current)||current.Length<=previous.Length)return false;
   for(int i=0;i<previous.Length;i++){
     var a=previous[i];var b=current[i];
     if(String.IsNullOrEmpty(a.id)||a.id!=b.id||a.role!=b.role||a.label!=b.label)return false;
   }
   for(int i=previous.Length;i<current.Length;i++)if(current[i].role!="user")return false;
   return true;
 }
 internal static bool NearEnd(double percent,double size,double height,float dpi){
   if(percent<0||size<=0||size>=100||height<=0)return false;
   double travel=Landing.Distance(height,size);
   // A single wheel notch in a short thread can cover most of its scroll
   // range. Do not take that explicit scroll back as following the tail.
   double tolerance=Math.Min(.12*travel,Math.Max(18*dpi,.035*height));
   return percent>=99.9999||(100-percent)*travel/100.0<=tolerance;
 }
 internal static bool FollowLatest(Scan s,Item[] data,Entry prompt,bool exactChat){
   if(!Waiting(data))return false;
   bool atEnd=NearEnd(s.Scroll.Percent,s.Scroll.View,s.Scroll.Box.Height,s.Dpi);
   if(exactChat&&(atEnd||s.Scroll.View>=100))return true;
   if(prompt==null||prompt.Box.IsEmpty)return false;
   double y=s.Scroll.Box.Height>0?s.Scroll.Box.Top:s.Frame.T+82*s.Dpi;
   double h=s.Scroll.Box.Height>0?s.Scroll.Box.Height:s.Frame.Height-130*s.Dpi;
   if(prompt.Visible&&(atEnd||s.Scroll.View>=100||prompt.Box.Top<=y+Math.Max(80*s.Dpi,h*.33)))return true;
   return exactChat&&s.Scroll.Percent>=0&&prompt.Box.Bottom<=y;
 }
 public static Outline Create(Scan scan,Item[] data,int prefer=-1,bool exactChat=false){
  var state=new Outline{Current=scan,Zoom=scan.Dpi,Data=data};
  var r=scan.Frame;var z=scan.Dpi;int left=scan.BodyX;
  if(scan.InDot||scan.Result!="ok"||r.Height<240*z||!ChatViewport.Fits(scan))return state;
  if(scan.Pane!=null&&scan.Pane.BlockReason(r)!=null)return state;
  int side=Math.Max(scan.SideEnd,ChatViewport.Left(scan));
  var all=scan.Elements.Where(e=>e.Box.IsEmpty||e.Box.Right>=left-35*z&&e.Box.Left<scan.BodyEnd+16*z).ToList();
  var vis=all.Where(e=>e.Visible&&e.Box.Top<r.B-65*z&&e.Box.Bottom>r.T+46*z&&e.Box.Left>left-40*z&&e.Box.Left<scan.BodyEnd).ToList();
  double line=scan.Scroll.Node!=null?scan.Scroll.Box.Top+66*z:r.T+Math.Max(128*z,r.Height*.164);
  var matches=Marks(vis,data);
  var hit=matches.Where(m=>m.Score>=30).OrderBy(m=>Math.Abs(m.Row.Box.Top-line)-Math.Min(80,m.Score)*z*.51).FirstOrDefault();
  bool mountedOnly=false;
  if(hit==null||(!matches.Any(m=>m.Row.Key.Length>=8||m.Score>=70)&&matches.Select(m=>m.Row.Pos).Distinct().Count()<=1)){
    var anchors=Marks(all,data).Where(m=>m.Row.Key.Length>=13).ToList();
    if(anchors.Select(m=>m.Row.Pos).Distinct().Count()>=2){
      hit=anchors.OrderBy(m=>m.Row.Box.IsEmpty?double.MaxValue:Math.Abs(m.Row.Box.Top-line)).First();
      matches=anchors;mountedOnly=true;
    }else if(data.Length<=6){
      var pair=matches.Where(m=>m.Row.Key.Length>=1&&m.Row.Key==Scan.Normalize(data[m.Number].label)).OrderBy(m=>Math.Abs(m.Row.Box.Top-line)).FirstOrDefault();
      hit=pair;
    }else hit=null;
  }
  if(hit==null&&exactChat&&prefer>=0&&prefer<data.Length&&all.Count>0&&data[prefer].role=="assistant"){
    hit=new Mark{Number=prefer,Header=-1,Row=vis.FirstOrDefault()??all[0]};matches.Add(hit);
  }
  var questionHits=QuestionMap.Pair(data,all,scan);
  if(Waiting(data)&&FollowLatest(scan,data,questionHits[data.Length-1],exactChat)){
    // A still-visible heading from the last answer does not belong to this question.
    hit=new Mark{Number=data.Length-1,Header=-1,Row=questionHits[data.Length-1]};
    mountedOnly=false;
  }
  if(hit!=null){
    state.Bound=true;int n=hit.Number;
    if(data[n].role=="user"){
     var nearby=matches.Where(m=>m.Number>n&&data[m.Number].role=="assistant"&&m.Row.Box.Top<=r.T+r.Height*.78).OrderBy(m=>m.Row.Box.Top).FirstOrDefault();
     if(nearby!=null)n=nearby.Number;
    }
    state.Active=n;state.Article=n;
    var owner=data[n];var chosen=matches.Where(m=>m.Number==n).Select(m=>m.Row.Pos).FirstOrDefault();
    var mark=matches.Where(m=>m.Number==n&&m.Header>=0&&m.Row.Box.Top<=line).OrderByDescending(m=>m.Row.Box.Top).ThenByDescending(m=>m.Score).FirstOrDefault();
    int chosenHead=mark==null?-1:mark.Header;
    int min=0,max=Int32.MaxValue;
    for(int i=0;i<data.Length;i++){
      var it=data[i];string key=Scan.Normalize(it.label);
      var a=it.role=="user"?questionHits[i]:Find(all,key,chosen);
      if(a==null&&it.heads.Length>0)a=Find(all,Scan.Normalize(it.heads[0].title),chosen);
      if(a==null&&it.cues.Length>0)a=Find(all,Scan.Normalize(it.cues[0].text),chosen);
      if(i<n&&a!=null&&a.Pos<chosen)min=Math.Max(min,a.Pos+1);
      if(i>n&&a!=null&&a.Pos>chosen)max=Math.Min(max,a.Pos-1);
      var item=new Target(it.label,a,0,i==n){Index=i,Question=it.role=="user",Message=true};state.List.Add(item);
    }
    var within=all.Where(e=>e.Pos>=min&&e.Pos<=max).ToList();
    var baseLevel=owner.heads.Length==0?0:owner.heads.Min(t=>t.level);
    for(int j=0;j<owner.heads.Length;j++){
     var hdr=owner.heads[j];string k=Scan.Normalize(hdr.title);
     var a=within.Where(e=>e.Key==k&&e.Pos>=min).OrderByDescending(e=>e.Level>0).ThenBy(e=>e.Pos).FirstOrDefault();
     if(a==null){
       var uniq=all.Where(e=>e.Level>0&&e.Key==k).ToList();
       if(uniq.Count==1&&data.Count(t=>t.heads.Any(q=>Scan.Normalize(q.title)==k))==1)a=uniq[0];
     }
     if(a!=null){
       min=a.Pos+1;if(a.Visible&&a.Box.Top<=line)chosenHead=Math.Max(chosenHead,j);
     }
     state.Heads.Add(new Target(hdr.title,a,Math.Max(0,hdr.level-baseLevel),false){Index=j});
    }
    if(mountedOnly&&!state.Heads.Any(t=>t.Hit!=null&&t.Hit.Visible)){
      var above=within.Any(t=>!t.Box.IsEmpty&&t.Box.Top<=line);
      var below=within.Any(t=>!t.Box.IsEmpty&&t.Box.Bottom>=line);
      if(!above||!below)state.Heads.Clear();
    }
    if(chosenHead>=0&&chosenHead<state.Heads.Count)state.Heads[chosenHead].Selected=true;
  }
  if(!state.Bound&&exactChat&&data.Length>0){
    // A turn may contain only tool activity on screen. Keep all questions
    // available whenever the foreground conversation is identified.
    state.Bound=true;
    state.Active=prefer>=0&&prefer<data.Length?prefer:0;
    for(int j=0;j<data.Length;j++){
      var item=data[j];
      state.List.Add(new Target(item.label,item.role=="user"?questionHits[j]:Find(all,Scan.Normalize(item.label)),0,j==state.Active){Index=j,Question=item.role=="user",Message=true});
    }
  }
  if(!state.Bound){
    var headers=all.Where(e=>e.Level>0&&e.Text.Length<300&&!e.Box.IsEmpty&&Math.Abs(e.Box.Left-left)<90*z&&e.Box.Height>7*z&&e.Box.Width>2*z).ToList();
    if(headers.Count==0)return state;
    var first=headers.Where(e=>e.Visible&&e.Box.Bottom>r.T+47*z&&e.Box.Top<r.B-140*z).OrderBy(e=>Math.Abs(e.Box.Top-line)).FirstOrDefault();
    if(first==null)return state;
    int start=0,end=int.MaxValue;
    foreach(var e in all.Where(x=>!x.Box.IsEmpty)){
     if(e.Box.Left>left+130*z&&e.Box.Right>=scan.BodyEnd-62*z&&e.Key.Length>5){
       if(e.Pos<first.Pos)start=Math.Max(start,e.Pos);else end=Math.Min(end,e.Pos);
     }
    }
    var hs=headers.Where(e=>e.Pos>start&&e.Pos<end).ToList();if(hs.Count==0)return state;
    // Keep only the visible group of headings when the local chat cannot be identified.
    int mid=hs.IndexOf(first);if(mid<0)return state;
    int a=mid,b=mid;
    while(a>0 && hs[a].Box.Top-hs[a-1].Box.Bottom<r.Height*1.16 && hs[a-1].Box.Top<hs[a].Box.Top && hs[a-1].Box.Top>r.T-r.Height*1.6)a--;
    while(b+1<hs.Count && hs[b+1].Box.Top-hs[b].Box.Bottom<r.Height*1.16 && hs[b+1].Box.Top>hs[b].Box.Top && hs[b+1].Box.Bottom<r.B+r.Height*1.6)b++;
    hs=hs.GetRange(a,b-a+1);
    int baseLevel=hs.Min(x=>x.Level);var active=hs.LastOrDefault(x=>x.Box.Top<=line);
    foreach(var e in hs)state.Heads.Add(new Target(e.Text,e,Math.Max(0,e.Level-baseLevel),e==active){Index=state.Heads.Count});
  }
  if(state.Bound)state.Rail=RailLayout.Calculate(scan,state.Questions.Count);
  int titleEdge=Math.Max(side+(int)(80*z),state.Rail.Visible?state.Rail.Bounds.Right+(int)(12*z):side);
  if(!scan.MarkerBounds.IsEmpty)titleEdge=Math.Max(titleEdge,(int)Math.Ceiling(scan.MarkerBounds.Right+12*z));
  int width=Math.Min((int)(256*z),left-titleEdge-(int)(34*z));
  if(width>=128*z){
    state.Width=width;state.X=(int)(left-33*z-width);
    state.Y=(int)(r.T+Math.Max(90*z,Math.Min(189*z,r.Height*.176)));
    state.Height=Math.Min((int)(r.Height*.63),(int)(r.B-state.Y-104*z));
  }
  state.Valid=state.OfferList||(state.Height>=75*z&&state.Heads.Count>0);
  return state;
 }
}
public class MessageIndex {public Item[] items;public bool matched;public bool primary;public int serial,binding;public MoreData extra;}
// A previous reader can still be finishing a large response when the user
// switches documents. Publish an immutable snapshot only for the current request.
internal sealed class ThreadBinding {
  int version;
  volatile MessageIndex state=new MessageIndex{items=new Item[0]};
  public MessageIndex Current{get{return state;}}
  public int Reset(){
    lock(this){version++;state=new MessageIndex{items=new Item[0],binding=version,serial=-version};return version;}
  }
  public bool Accept(MessageIndex update){
    lock(this){
      if(version==0||update==null||update.binding!=version||update.items==null)return false;
      if(!update.matched&&update.items.Length>0)return false;
      state=update;return true;
    }
  }
}
internal class DataSource:IDisposable,IRecordSource {
 int IRecordSource.Serial{get{return Serial;}}
 readonly ThreadBinding binding=new ThreadBinding();Process child;
 public MessageIndex State{get{return binding.Current;}}
 public Item[] Items{get{return State.items;}}
 public bool Matched{get{return State.matched;}}
 public bool Primary{get{return State.primary;}}
 public int Serial{get{return State.serial;}}
 public event Action<MoreData> Response;
 int request;
 public int Request(int serial,string mode,string id,bool raw){
   int seq=Interlocked.Increment(ref request);
   try{
    if(input==null||serial!=Serial||!Matched)return -1;
     string q=new JavaScriptSerializer().Serialize(new {cmd="extra",serial=serial,seq=seq,mode=mode,id=id,raw=raw});
     lock(input){input.WriteLine(q);}return seq;
   }catch{return -1;}
 }
 StreamWriter input;string lastCommand="";
 public void Header(List<string> labels){
    if(input==null)return;
    try{
      var js=new JavaScriptSerializer();
      var values=labels.Take(22).ToArray();
      var key=js.Serialize(values);
      lock(input){
        if(lastCommand==key)return;
        int token=binding.Reset();
        input.WriteLine(js.Serialize(new {cmd="header",values=values,binding=token}));
        lastCommand=key;
      }
    }catch{}
 }
 public void Suspend(){Header(new List<string>());}
 public void Start(){
   string baseDir=AppDomain.CurrentDomain.BaseDirectory,js=Path.Combine(baseDir,"margin-data.cjs");
   string id=Environment.GetEnvironmentVariable("CODEX_THREAD_ID")??Environment.GetEnvironmentVariable("CODEX_SESSION_ID");
   if(!File.Exists(js))return;
   string node=Environment.GetEnvironmentVariable("DIALOGUE_NODE");
   if(string.IsNullOrEmpty(node))node=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","agy-fast-node","node.exe");
   if(!Path.IsPathRooted(node)||!File.Exists(node)||!String.Equals(Path.GetFileName(node),"node.exe",StringComparison.OrdinalIgnoreCase))return;
   var si=new ProcessStartInfo(node,"\""+js+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=baseDir};
   si.EnvironmentVariables.Remove("NODE_OPTIONS");
   child=new Process();child.StartInfo=si;var parser=new JavaScriptSerializer{MaxJsonLength=1024*1024*64};
   child.OutputDataReceived+=(o,e)=>{try{if(!string.IsNullOrEmpty(e.Data)){
      MessageIndex model=parser.Deserialize<MessageIndex>(e.Data);if(model!=null&&model.extra!=null){var cb=Response;if(cb!=null&&model.extra.serial==Serial&&Matched)cb(model.extra);}else binding.Accept(model);
    }}catch{}};
   child.ErrorDataReceived+=(o,e)=>{};
   try{child.Start();input=new StreamWriter(child.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};child.BeginOutputReadLine();child.BeginErrorReadLine();}catch{child=null;}
 }
 public void Dispose(){if(child!=null)try{if(input!=null)input.Dispose();child.Dispose();}catch{}}
}
}
