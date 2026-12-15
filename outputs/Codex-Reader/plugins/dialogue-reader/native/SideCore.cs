using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using UI=System.Windows.Automation.AutomationElement;
using Rect=System.Windows.Rect;

namespace SideRead {
internal static class Native {
 [StructLayout(LayoutKind.Sequential)] public struct R {public int L,T,Rt,B;public int Width{get{return Rt-L;}}public int Height{get{return B-T;}}}
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w,out uint p);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w,out R r);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr w);
 [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size,Tick; }
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput data);
 // Windows supplies a timestamp only. No input hooks or history are needed.
 internal static bool Idle(){
   var info=new LastInput{Size=8};
   if(!GetLastInputInfo(ref info))return false;
   uint elapsed=unchecked((uint)Environment.TickCount-info.Tick);
   return elapsed>1400&&elapsed<0x80000000u;
 }
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
 public static IntPtr Cached;static uint cachedProcess;
 [ThreadStatic] static IntPtr ignoredWindow;
 [ThreadStatic] static uint ignoredProcess;
 public static bool IsCodex(IntPtr hwnd){
  if(hwnd==IntPtr.Zero||IsIconic(hwnd)||!IsWindowVisible(hwnd))return false;
  uint pid;GetWindowThreadProcessId(hwnd,out pid); if (pid==0)return false;
  if(Cached==hwnd && pid==cachedProcess)return true;
  if(ignoredWindow==hwnd&&ignoredProcess==pid)return false;
  // On .NET Framework, ProcessName may enumerate the whole process list.
  // Resolve each new foreground process only once, and never keep its name.
  ignoredWindow=hwnd;ignoredProcess=pid;
  try{using(var p=Process.GetProcessById((int)pid)){
   var f=p.MainModule.FileName;
   if(!Regex.IsMatch(f,@"\\WindowsApps\\OpenAI\.Codex_[^\\]+\\app\\(?:ChatGPT|Codex)\.exe$",RegexOptions.IgnoreCase))return false;
   ignoredWindow=IntPtr.Zero;ignoredProcess=0;Cached=hwnd;cachedProcess=pid;return true;
  }}catch{return false;}
 }
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle,uint flag);
 public static bool TransientOf(IntPtr parent,IntPtr popup){
   if(parent==IntPtr.Zero||popup==parent||popup==IntPtr.Zero||IsIconic(parent)||!IsWindowVisible(parent))return false;
   uint host,other;GetWindowThreadProcessId(parent,out host);GetWindowThreadProcessId(popup,out other);
   if(host==0||host!=other)return false;
   for(int i=0;i<4&&popup!=IntPtr.Zero;i++){
     popup=GetWindow(popup,4);
     if(popup==parent)return true;
   }
   return false;
 }
 public static float Zoom(IntPtr h){try{return Math.Max(1f,GetDpiForWindow(h)/96f);}catch{return 1f;}}
}
internal class Entry{
 public UI Node;public Rect Box;public string Text="",Key="";public int Level,Pos;public bool Visible;
}
internal class Scan {
 public List<Entry> Elements=new List<Entry>();
 public List<Rect> ContentControls=new List<Rect>();public List<string> Labels=new List<string>();
 public int DocCount,MainX,MainWidth,BodyX,BodyEnd,SideEnd,VisibleCount,TitleCount,Elapsed,EditX,EditY,EditWidth,EditHeight,Total;
 public IntPtr Handle;public Native.R Frame;public float Dpi;public UI Document;public ChatViewport Pane;
 public int NativeNavCount,ButtonCount,PhysicalMarks;
 public Rect MarkerBounds=Rect.Empty;
 public UI FirstMarker; public Rect FirstMarkerBox=Rect.Empty;public string Result;public UI Root;public PageScroll Scroll=new PageScroll();
 public static string Normalize(string x){
  if(string.IsNullOrEmpty(x))return "";
  var sb=new StringBuilder();foreach(char ch in x){if(Char.IsLetterOrDigit(ch))sb.Append(Char.ToLowerInvariant(ch)); if(sb.Length>=300)break;}return sb.ToString();
 }
 static Condition Is(ControlType t){return new PropertyCondition(UI.ControlTypeProperty,t);}
 // Dot shares the Windows process, caption and composer geometry with Codex.
 // Only the active top-level document counts. A sidebar button, question or
 // heading mentioning Dot is never a mode switch.
 internal static bool IsDot(string documentName){
   if(String.IsNullOrWhiteSpace(documentName))return false;
   var title=documentName.Normalize(NormalizationForm.FormKC).Trim(' ','\t','\r','\n','\u200b','\ufeff');
   return Regex.IsMatch(title,@"^(?:(?:ChatGPT|Codex)\s*[-–—|·]\s*)?Dot(?:\s*[-–—|·]\s*(?:ChatGPT|Codex))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 internal bool InDot{get{return Result=="dot"||(Labels.Count>=2&&IsDot(Labels[1]));}}
 static int ToLevel(object obj){try{int k=Convert.ToInt32(obj);if(k>=80050)k-=80050;return k>0&&k<=9?k:0;}catch{return 0;}}
 public static Scan Capture(IntPtr h,Scan previous=null){
  var s=new Scan{Handle=h,Dpi=Native.Zoom(h),Result="ok"};var watch=Stopwatch.StartNew();
  try{
   if(!Native.IsCodex(h)){s.Result="outside";return s;}
   if(!Native.GetWindowRect(h,out s.Frame)){s.Result="bounds";return s;}
   var root=UI.FromHandle(h);s.Root=root;var r=s.Frame;
   // The first document is normally the shell. Avoid a complete descent into
   // every embedded table, history item and file preview just to find it.
   UI doc=root.FindFirst(TreeScope.Descendants,Is(ControlType.Document));
   if(doc!=null){
     var outer=doc.Current.BoundingRectangle;
     if(outer.IsEmpty||outer.Width<r.Width*.7||outer.Height<r.Height*.55){
       doc=null;
       foreach(UI a in root.FindAll(TreeScope.Descendants,Is(ControlType.Document))){
         var b=a.Current.BoundingRectangle;
         if(!b.IsEmpty&&b.Width>=r.Width*.7&&b.Height>=r.Height*.55){doc=a;break;}
       }
     }
   }
   if(doc==null){s.Result="no-document";return s;}
   s.Document=doc;s.DocCount=1;
   s.Labels.Add(root.Current.Name??"");s.Labels.Add(doc.Current.Name??"");
   if(s.InDot){s.Result="dot";return s;}
   var topArea=new List<Entry>();
   var db=doc.Current.BoundingRectangle;
   s.MainX=(int)db.Left;s.MainWidth=(int)db.Width;
   if(previous!=null&&previous.Handle==h&&previous.Pane!=null&&previous.Labels.Take(2).SequenceEqual(s.Labels))
     s.Pane=previous.Pane.Refresh(s);
   if(s.Pane==null)s.Pane=ChatViewport.Locate(s);
   if(s.Pane==null){s.Result="no-chat";return s;}
   s.Pane.Document=doc;s.Pane.DocumentName=s.Labels[1];
   var field=s.Pane.Field;
   s.EditX=(int)field.Left;s.EditY=(int)field.Top;s.EditWidth=(int)field.Width;s.EditHeight=(int)field.Height;
   s.BodyX=s.EditX-(int)(20*s.Dpi);s.BodyEnd=s.EditX+s.EditWidth+(int)(19*s.Dpi);
   var blocked=s.Pane.BlockReason(s.Frame);
   if(blocked!=null){s.Result=blocked;return s;}
   var scope=s.Pane.ConversationScope();
   var c=new CacheRequest();c.Add(UI.BoundingRectangleProperty);c.Add(UI.ControlTypeProperty);c.Add(UI.NameProperty);c.Add(UI.HeadingLevelProperty);c.Add(UI.IsOffscreenProperty);
   var cond=new OrCondition(Is(ControlType.Text),Is(ControlType.Group),Is(ControlType.Button),Is(ControlType.ComboBox),Is(ControlType.Table),Is(ControlType.DataGrid),Is(ControlType.Document),Is(ControlType.List));
   var markerPositions=new List<Rect>();Rect labelled=Rect.Empty;
   using(c.Activate()){
    var rows=scope.FindAll(TreeScope.Descendants,cond);s.Total=rows.Count;
    for(int i=0;i<rows.Count;i++){
     try{
     var node=rows[i];Rect box=node.Cached.BoundingRectangle;string text=node.Cached.Name??"";
     if(node.Cached.ControlType==ControlType.Document){
       s.DocCount++;
       if(!box.IsEmpty&&box.Width>=80*s.Dpi&&box.Height>=20*s.Dpi&&box.Width<db.Width*.96&&box.Height<db.Height*1.5)s.ContentControls.Add(box);
       continue;
     }
     if(node.Cached.ControlType==ControlType.ComboBox||node.Cached.ControlType==ControlType.Table||node.Cached.ControlType==ControlType.DataGrid){
      if(!box.IsEmpty&&box.Width>0&&box.Height>0)s.ContentControls.Add(box);
      continue;
     }
     int level=ToLevel(node.GetCachedPropertyValue(UI.HeadingLevelProperty));
     bool vis=!node.Cached.IsOffscreen&&!box.IsEmpty&&box.Width>0&&box.Height>0&&box.Bottom>db.Top&&box.Top<db.Bottom;
     if(vis&&box.Bottom<r.T+110*s.Dpi&&box.Height<49*s.Dpi&&text.Length>1&&text.Length<230&&box.Left>r.L+15*s.Dpi)
      topArea.Add(new Entry{Text=text,Box=box});
     if(node.Cached.ControlType==ControlType.Button){
       s.ButtonCount++;
       if(!box.IsEmpty&&box.Height>=6*s.Dpi&&box.Height<=16*s.Dpi&&box.Width>=22*s.Dpi&&box.Width<=48*s.Dpi&&box.Left>db.Left&&box.Left<s.EditX-100*s.Dpi)markerPositions.Add(box);
     }
     if(!box.IsEmpty&&box.Bottom>=db.Top&&box.Top<=db.Bottom&&box.Width<200*s.Dpi&&Regex.IsMatch(text.Trim(),@"^(?:跳转到用户消息\s*\d+|跳至(?:用戶|使用者)訊息\s*\d+|跳至已加入書籤的第\s*\d+|Jump to user message\s*\d+)",RegexOptions.IgnoreCase)){
       if(box.Height>0&&box.Width>0&&box.Left>=db.Left-2&&box.Right<=db.Right+2){
         if(s.FirstMarker==null){s.FirstMarker=node;s.FirstMarkerBox=box;}
         s.MarkerBounds.Union(box);s.NativeNavCount++;
       }
       continue;
     }
     if(vis&&box.Width<180*s.Dpi&&(text=="用户消息"||text=="用戶訊息"||text=="使用者訊息"||text=="User messages"))labelled=box;
     if(node.Cached.ControlType==ControlType.Button||node.Cached.ControlType==ControlType.List)continue;
     if(level>0)s.TitleCount++;if(vis)s.VisibleCount++;
     if(string.IsNullOrWhiteSpace(text)||box.IsEmpty&&level==0)continue;
     if(!box.IsEmpty&&box.Right<=db.Left+18*s.Dpi)continue;
     if(text.Length>1024)text=text.Substring(0,1024);
     var key=Normalize(text);if(key.Length==0)continue;
     s.Elements.Add(new Entry{Node=node,Box=box,Text=text,Key=key,Level=level,Visible=vis,Pos=i});
     }catch(COMException){continue;}catch(ElementNotAvailableException){continue;}
    }
   }
   // Original controls supply placement only. Questions and jumps use our own index.
   var strip=markerPositions.GroupBy(x=>Math.Round(x.Left/s.Dpi)).OrderByDescending(g=>g.Count()).FirstOrDefault();
   if(strip!=null)s.PhysicalMarks=strip.Count();
   if(!labelled.IsEmpty&&labelled.Width<=66*s.Dpi&&labelled.Width>=8*s.Dpi&&labelled.Height>0
      &&(s.MarkerBounds.IsEmpty||s.MarkerBounds.IntersectsWith(labelled)))s.MarkerBounds.Union(labelled);
   var positions=s.Elements.Where(x=>x.Visible&&x.Box.Left>s.MainX+24*s.Dpi&&x.Box.Width>18*s.Dpi&&x.Box.Top>r.T+48*s.Dpi&&x.Box.Bottom<r.B-52*s.Dpi).ToList();
   var column=positions.Where(x=>x.Key.Length>=7&&x.Box.Left>s.MainX+Math.Min(65*s.Dpi,s.MainWidth*.09)&&x.Box.Left<s.MainX+s.MainWidth*.73).GroupBy(x=>(int)(Math.Round(x.Box.Left/(16*s.Dpi)))).OrderByDescending(g=>g.Sum(e=>Math.Min(75,e.Key.Length)+(e.Level>0?25:0))).FirstOrDefault();
   if(column!=null&&Math.Abs(column.Min(v=>v.Box.Left)-s.BodyX)<50*s.Dpi)s.BodyX=Math.Min(s.BodyX,(int)column.Min(v=>v.Box.Left));
   s.SideEnd=ChatViewport.Left(s);
   foreach(var x in positions){
    if(x.Box.Right<s.BodyX-32*s.Dpi&&x.Box.Left<s.BodyX-76*s.Dpi&&x.Box.Top>r.T+r.Height*.18&&x.Box.Bottom<r.B-r.Height*.16)s.SideEnd=Math.Max(s.SideEnd,(int)x.Box.Right);
   }
   if(!ChatViewport.Fits(s))s.Result="no-margin";else s.Scroll=PageScroll.Identify(s);
   if(s.MarkerBounds.IsEmpty&&strip!=null&&strip.Count()>=3&&s.Scroll.Node!=null){
    var ordered=strip.OrderBy(x=>x.Top).ToArray();
    if(ordered[0].Left>=s.Scroll.Box.Left&&ordered[0].Left<s.Scroll.Box.Left+60*s.Dpi&&
       ordered.Skip(1).Select((v,i)=>Math.Abs(v.Top-ordered[i].Bottom)).All(g=>g<5*s.Dpi))
      foreach(var mark in ordered)s.MarkerBounds.Union(mark);
   }
   double floor=s.Scroll.Node==null?r.T+76*s.Dpi:Math.Min(r.T+90*s.Dpi,s.Scroll.Box.Top+3*s.Dpi);
   double startX=s.Scroll.Node==null?Math.Max(s.SideEnd,r.L):s.Scroll.Box.Left;
   foreach(var candidate in topArea.Where(e=>e.Box.Top<floor&&e.Box.Left>=startX-3*s.Dpi&&e.Box.Left<Math.Max(s.EditX,startX+450*s.Dpi)).OrderBy(e=>e.Box.Left))
     if(!s.Labels.Contains(candidate.Text))s.Labels.Add(candidate.Text);
   // A busy accessibility query may finish after a mode or thread change.
   var liveName=doc.Current.Name??"";
   if(liveName!=s.Labels[1])s.Result=IsDot(liveName)?"dot":"changed-page";
  }catch(Exception e){s.Result=e.GetType().Name;}
  s.Elapsed=(int)watch.ElapsedMilliseconds;return s;
 }
 public Entry Sample(){
    double y=Frame.T+Frame.Height*.4;
    return Elements.Where(e=>e.Visible&&!e.Box.IsEmpty&&e.Box.Left>=BodyX-22*Dpi&&e.Box.Left<BodyEnd&&e.Box.Width>25*Dpi&&e.Box.Top>Frame.T+65*Dpi&&e.Box.Top<Frame.B-160*Dpi).OrderBy(e=>Math.Abs(e.Box.Top-y)).FirstOrDefault();
 }
 public bool SamePage(){
  try{
   if(InDot||Pane!=null&&!Pane.Matches())return false;
   if(Root==null||Document==null||Labels.Count<2||Root.Current.Name!=Labels[0]||Document.Current.Name!=Labels[1])return false;
   if(Scroll.Node!=null&&(Pane==null||!Object.ReferenceEquals(Scroll.Node,Pane.Node))){
    Rect b=Scroll.Node.Current.BoundingRectangle;
    if(b.IsEmpty||Math.Abs(b.Left-Scroll.Box.Left)>Dpi*3||Math.Abs(b.Width-Scroll.Box.Width)>Dpi*4)return false;
   }
   if(FirstMarker!=null){
    Rect marker=FirstMarker.Current.BoundingRectangle;
    if(marker.IsEmpty||Math.Abs(marker.Left-FirstMarkerBox.Left)>Dpi*2||Math.Abs(marker.Top-FirstMarkerBox.Top)>Dpi*3)return false;
   }
   return true;
  }catch{return false;}
 }
 public double DisplayShift;
 public bool IsControl(double x,double y){
    for(int i=0;i<ContentControls.Count;i++){var b=ContentControls[i];if(!b.IsEmpty&&b.Contains(x,y-DisplayShift))return true;}
    return false;
 }
 public Scan Shift(double delta,double pivot=Double.PositiveInfinity,double growth=0){
    Scan c=(Scan)MemberwiseClone();c.DisplayShift=0;c.Elements=new List<Entry>(Elements.Count);
    c.ContentControls=new List<Rect>(ContentControls.Count);
    foreach(var entry in ContentControls){
      var q=entry;
      if(q.Top>pivot)q.Offset(0,growth);
      else if(q.Bottom>=pivot&&q.Height>40*Dpi)q.Height=Math.Max(1,q.Height+growth);
      q.Offset(0,delta);c.ContentControls.Add(q);
    }
    foreach(Entry e in Elements){
      if(e.Box.IsEmpty||e.Box.Left<BodyX-42*Dpi||e.Box.Left>BodyEnd){c.Elements.Add(e);continue;}
      var b=e.Box;b.Offset(0,delta+(b.Top>pivot?growth:0));
      c.Elements.Add(new Entry{Text=e.Text,Key=e.Key,Level=e.Level,Pos=e.Pos,Box=b,Node=e.Node,Visible=b.Bottom>=Frame.T+51*Dpi&&b.Top<(EditY!=0?EditY-30*Dpi:Frame.B-80*Dpi)});
    }
    if(Scroll.Distance()>0)c.Scroll=Scroll.WithPercent(Scroll.Percent-delta*100.0/Scroll.Distance());
    return c;
 }
 public string Metrics(){
  return string.Format("status={0} size={1}x{2} scale={3} documents={4} texts={5} visible={6} headings={7} docX={8} editX={9} editWidth={10} textX={11} leftEnd={12} ms={13}",Result,Frame.Width,Frame.Height,Dpi,DocCount,Total,VisibleCount,TitleCount,MainX-Frame.L,EditX-Frame.L,EditWidth,BodyX-Frame.L,SideEnd-Frame.L,Elapsed)+string.Format(" scrolls={0} height={1:F1} percent={2:F2} size={3:F2}",Scroll.Count,Scroll.Node==null?0:Scroll.Box.Height,Scroll.Percent,Scroll.View)+" widgets="+ContentControls.Count+" markerCount="+NativeNavCount+" buttons="+ButtonCount+" narrow="+PhysicalMarks+" markerBounds="+(MarkerBounds.IsEmpty?"none":MarkerBounds.ToString())+" chatWidth="+(Pane==null?0:Pane.Box.Width);
 }
}
}
