using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
namespace SideRead {
 internal class MarginForm: Form {
  DataSource source=new DataSource();Item[] lastData;Ticks ticks=new Ticks();Entry sample;DateTime rescan=DateTime.MinValue;string lastClick="none";bool navigating; Outline view;bool questions=false,dark=false,compact=false; int hover=-1,first=0,tipIndex=-1,oldActive=-2;
  System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();DateTime next=DateTime.MinValue,noticeUntil=DateTime.MinValue;
  Native.R old;string note=null,metrics;volatile bool busy;IntPtr last;ToolTip tip=new ToolTip{InitialDelay=320,ReshowDelay=100,AutoPopDelay=5500};
  Font main,small,bold; float scale=1f; int header,row,pad;
  NotifyIcon tray;ReaderMenu menu;ReaderItem theme,pause,avoid,useRail,copyItem,extraItem;string menuTitle;
  Point defaultPoint;bool canPlace;int resetCount,resetScans;long lastResetUs;RecordHost details;readonly Annotation annotation=new Annotation();readonly Sections sections=new Sections(); readonly QuestionMap jumpMap=new QuestionMap();bool yielding,popupHidden;int lightReflows; EventWaitHandle close;
  public MarginForm(string status,EventWaitHandle stop){
   close=stop;metrics=status;
   Text="对话阅读 · 左侧目录";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
   DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
   AccessibleName="回答标题导航";
   if(!String.IsNullOrEmpty(metrics))ReaderMenu.StateNotice=msg=>{try{File.AppendAllText(metrics+".menu",DateTime.Now.ToString("HH:mm:ss.fff")+" "+msg+Environment.NewLine,Encoding.UTF8);}catch{}};
   menu=new ReaderMenu();
   copyItem=menu.Add("复制小标题",Symbol.Copy,(o,e)=>{if(!String.IsNullOrEmpty(menuTitle))CopyText(menuTitle);});
   menu.Add("恢复目录默认位置",Symbol.Reset,(o,e)=>ResetPosition());
   menu.Add("刷新目录",Symbol.Refresh,(o,e)=>{next=rescan=DateTime.MinValue;});
   extraItem=menu.Add("扩展记录",Symbol.Details,(o,e)=>OpenExtras());
   menu.Split();
   useRail=menu.Add("自定义问答短线",Symbol.Lines,null,true);useRail.Checked=true;
   useRail.CheckedChanged+=(o,e)=>{if(!useRail.Checked)ticks.Hide();else QueueFit();};
   avoid=menu.Add("批注时自动避让",Symbol.Comment,null,true);avoid.Checked=true;
   avoid.CheckedChanged+=(o,e)=>{annotation.Reset();if(yielding){yielding=false;QueueFit();}};
   theme=menu.Add("深色外观",Symbol.Moon,null,true);
   theme.CheckedChanged+=(o,e)=>{dark=theme.Checked;Invalidate();ticks.SetTheme(dark);};
   menu.Split();
   pause=menu.Add("暂停显示",Symbol.Pause,(o,e)=>{pause.Checked=!pause.Checked;});
   pause.CheckedChanged+=(o,e)=>{
     pause.Text=pause.Checked?"恢复显示":"暂停显示";pause.Glyph=pause.Checked?Symbol.Play:Symbol.Pause;
     if(pause.Checked){ticks.Hide();Hide();}else{next=DateTime.MinValue;clock.Interval=30;QueueFit();}
   };
   menu.Add("退出对话阅读",Symbol.Exit,(o,e)=>Close());
   menu.Opening+=(o,e)=>{
     copyItem.Available=menu.SourceControl==this&&!String.IsNullOrEmpty(menuTitle);
     // The taskbar can itself take foreground before its menu opens.
     // Always offer the entry and resolve the binding again at click time.
     extraItem.Available=true;
     menu.Prepare(scale,dark);
   };
   menu.Closed+=(o,e)=>{tip.Active=true;tipIndex=-1;};
   menu.Prepare(1,false);
   tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application,Text="对话阅读 · 左侧目录（右键退出）",ContextMenuStrip=menu,Visible=true};
   tray.DoubleClick+=(o,e)=>{pause.Checked=!pause.Checked;};
   MouseLeave+=(o,e)=>{int before=hover;hover=-1;tipIndex=-1;tip.SetToolTip(this,null);InvalidateEntry(before);};
   ticks.UserJump=Jump;ticks.OpenRecords=OpenExtras;source.Start();SetScale(1);clock.Interval=30;clock.Tick+=(o,e)=>Tick();clock.Start();
   var ready=Handle;
  }
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x00000080;return c;}}
  protected override void WndProc(ref Message m){if(m.Msg==0x0021){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
  int D(double n){return (int)Math.Round(n*scale);}
  void SetScale(float z){scale=z;pad=D(13);row=D(34);header=D(41);
    if(main!=null){main.Dispose();small.Dispose();bold.Dispose();}
    if(menu!=null)menu.Prepare(z,dark);
   main=new Font("Microsoft YaHei UI",D(13),FontStyle.Regular,GraphicsUnit.Pixel);
    small=new Font("Microsoft YaHei UI",D(12),FontStyle.Regular,GraphicsUnit.Pixel);
    bold=new Font("Microsoft YaHei UI",D(13),FontStyle.Bold,GraphicsUnit.Pixel);
  }
  void Stats(string text){
    if(string.IsNullOrEmpty(metrics))return;
    try{File.WriteAllText(metrics,DateTime.Now.ToString("s")+" "+text,Encoding.UTF8);}catch{}
  }
  readonly Placement position=new Placement();
  Rectangle dragArea,lastArea;
  bool releasing;
  ScrollIndex index;
  int cachedSteps,headingPaints,quickResumes,dragCount;bool suspended;
  DateTime retiredAt=DateTime.MinValue,capturedAt=DateTime.MinValue;
  bool restored=false;Scan pendingSnapshot;DateTime pendingSnapshotAt;
  DateTime movingUntil=DateTime.MinValue;
  int generation,clickCount;Target down;Point downPoint;int pendingId=-1,pendingArticle=-1;
  DateTime reportAt=DateTime.MinValue,guardUntil=DateTime.MinValue,peek=DateTime.MinValue;double landing=double.NaN;
  string pendingName="";bool downHeader;int fullReads;DateTime lastWheel=DateTime.MinValue;
  void Unlock(){pendingId=-1;pendingArticle=-1;pendingName="";landing=double.NaN;}
  readonly LayoutPause layoutPause=new LayoutPause();
  System.Windows.Automation.AutomationElement dotPage;
  readonly Stopwatch layoutTime=Stopwatch.StartNew();
  long probeAfter;
  bool probingLayout,quiet;
  int layoutPauses,layoutChecks,boundSerial;
  void HideNavigation(){
    down=null;downHeader=false;hover=tipIndex=-1;
    tip.Hide(this);ticks.Hide();Hide();
  }
  // Drop both the native window state and the reader binding. Returning to
  // the same coordinates must never resurrect an outline from another chat.
  void ChangeDocument(System.Windows.Automation.AutomationElement dot){
    generation++;dotPage=dot;layoutPause.Clear();pendingSnapshot=null;
    view=null;sample=null;index=null;lastData=null;boundSerial=0;
    sections.Reset();jumpMap.Reset();annotation.Reset();Unlock();
    first=0;oldActive=-2;note=menuTitle=null;canPlace=yielding=restored=popupHidden=false;
    if(position.Armed)CancelDrag();
    if(menu.Visible)menu.Close(ToolStripDropDownCloseReason.AppClicked);
    HideNavigation();ticks.ClearChat();tip.SetToolTip(this,null);
    source.Suspend();if(details!=null)details.InvalidateIfChanged();
    probeAfter=0;peek=next=rescan=DateTime.MinValue;
    if(metrics!=null)Stats("document="+(dot==null?"changed":"dot")+" visible="+Visible+" railVisible="+ticks.Visible+" items="+source.Items.Length+" scans="+fullReads);
  }
  void PauseLayout(ChatViewport pane,string reason){
    generation++;layoutPauses++;pendingSnapshot=null;
    layoutPause.Park(pane,reason);probeAfter=0;
    annotation.Reset();yielding=false;
    HideNavigation();
    if(metrics!=null)Stats("layout="+reason+" visible="+Visible+" railVisible="+ticks.Visible+" scans="+fullReads+" pauses="+layoutPauses+" checks="+layoutChecks);
  }
  // A divider can move or a preview can open without a Win32 window resize.
  // Watch the original conversation container even while the two forms are hidden.
  void CheckLayout(IntPtr h){
    if(probingLayout||layoutTime.ElapsedMilliseconds<probeAfter)return;
    var pane=layoutPause.Active?layoutPause.Watch:view==null?null:view.Current.Pane;
    var doc=dotPage??(pane==null?null:pane.Document);
    if(doc==null)return;
    int epoch=generation;var frame=old;
    probeAfter=layoutTime.ElapsedMilliseconds+(layoutPause.Moving?38:quiet?330:layoutPause.Active||dotPage!=null?80:95);
    probingLayout=true;
    ThreadPool.QueueUserWorkItem(o=>{
      string title=null;try{title=doc.Current.Name??"";}catch{}
      bool dot=Scan.IsDot(title);
      var b=dot||pane==null?System.Windows.Rect.Empty:pane.Measure();
      if(IsDisposed||Disposing)return;
      try{BeginInvoke((Action)(()=>{
        probingLayout=false;
        if(epoch!=generation||h!=last||suspended||Native.GetForegroundWindow()!=h)return;
        if(dot){
          if(dotPage==null)ChangeDocument(doc);
          else if(metrics!=null&&DateTime.Now>=reportAt){
            Stats("document=dot visible="+Visible+" railVisible="+ticks.Visible+" items="+source.Items.Length+" scans="+fullReads);
            reportAt=DateTime.Now.AddSeconds(3);
          }
          return;
        }
        if(dotPage!=null||title==null||pane==null||title!=pane.DocumentName){ChangeDocument(null);return;}
        if(position.Armed)return;
        if(!layoutPause.Active&&(view==null||view.Current.Pane!=pane))return;
        layoutChecks++;
        if(!layoutPause.Active){
          if(ChatViewport.SameExtent(pane.Box,b,pane.Scale))return;
          PauseLayout(pane,ChatViewport.HasRightPanel(b,frame,pane.Scale)?ChatViewport.Panel:"resizing");
        }
        if(!layoutPause.Ready(b,frame,layoutTime.ElapsedMilliseconds)){
          if(metrics!=null&&DateTime.Now>=reportAt){
            Stats("layout="+layoutPause.Reason+" width="+b.Width+" visible="+Visible+" railVisible="+ticks.Visible+" scans="+fullReads+" pauses="+layoutPauses+" checks="+layoutChecks);
            reportAt=DateTime.Now.AddSeconds(2);
          }
          return;
        }
        layoutPause.Clear();probeAfter=0;
        // Only reuse positions after validating the same chat AND geometry.
        bool reuse=view!=null&&view.Current.Pane!=null&&ChatViewport.SameExtent(view.Current.Pane.Box,b,pane.Scale);
        if(!reuse){view=null;index=null;sample=null;rescan=DateTime.MinValue;Unlock();}
        restored=true;peek=next=DateTime.MinValue;
        if(metrics!=null)Stats("layout=resuming cached="+reuse+" checks="+layoutChecks+" scans="+fullReads);
      }));}catch(InvalidOperationException){}
    });
  }
  void Tick(){
   if(close.WaitOne(0)){Close();return;}
   if(details!=null)details.InvalidateIfChanged();
   if(menu.Visible||ticks.MenuVisible){
     if(last!=IntPtr.Zero&&last==Native.GetForegroundWindow())CheckLayout(last);
     return;
   }
   if(position.TakeFailure()){note="位置已应用，但无法保存到磁盘";noticeUntil=DateTime.Now.AddSeconds(4);Invalidate();}
   if(position.Armed){
    if(!Capture||Native.GetForegroundWindow()!=last||!Visible)CancelDrag();
    else return;
   }
   if(note!=null&&DateTime.Now>=noticeUntil){note=null;Fit();}
   IntPtr h=Native.GetForegroundWindow();
   if(details!=null&&details.ProcessId>0&&details.Running){
     uint foregroundPid;Native.GetWindowThreadProcessId(h,out foregroundPid);
     if(foregroundPid==details.ProcessId){
       // Temporarily put only the two overlay windows away. Their lifecycle
       // has no influence on the standalone records window.
       if(Visible)Hide();if(ticks.Visible)ticks.Hide();
       if(!suspended){generation++;suspended=true;clock.Interval=110;retiredAt=DateTime.Now;down=null;annotation.Reset();yielding=false;}
       return;
     }
   }
   if(!suspended&&!pause.Checked&&view!=null&&Native.TransientOf(last,h)){
     Native.R pop;
     if(Native.GetWindowRect(h,out pop)){
       var rect=Rectangle.FromLTRB(pop.L,pop.T,pop.Rt,pop.B);
       if((Visible&&Bounds.IntersectsWith(rect))||(ticks.Visible&&ticks.Bounds.IntersectsWith(rect))){
        popupHidden=true;Hide();ticks.Hide();
       }
     }
     return;
   }
   if(popupHidden){popupHidden=false;if(last==h)Fit();}
   if(pause.Checked||!Native.IsCodex(h)){
     if(ticks.Visible)ticks.Hide();if(Visible)Hide();
    if(!suspended){
      generation++;suspended=true;clock.Interval=150;retiredAt=DateTime.Now;down=null;annotation.Reset();yielding=false;peek=DateTime.MinValue;Stats("inactive");
    }
    if(view!=null&&DateTime.Now>retiredAt.AddMinutes(2)){view=null;last=IntPtr.Zero;sample=null;index=null;}
    return;
   }
   Native.R now;if(!Native.GetWindowRect(h,out now))return;
   if(suspended){clock.Interval=30;suspended=false;restored=true;peek=next=DateTime.MinValue;}
   if(h!=last||now.L!=old.L||now.T!=old.T||now.Width!=old.Width||now.Height!=old.Height){
     bool resizing=h==last;
     HideNavigation();layoutPause.Clear();dotPage=null;probeAfter=0;pendingSnapshot=null;
     next=resizing?DateTime.Now.AddMilliseconds(80):DateTime.MinValue;
     rescan=DateTime.MinValue;old=now;last=h;sample=null;generation++;restored=false;view=null;index=null;annotation.Reset();yielding=false;
     canPlace=false;Unlock();
     if(!resizing){sections.Reset();jumpMap.Reset();source.Suspend();}
   }
   bool idle=Native.Idle()&&!position.Armed&&!navigating&&down==null&&!ticks.IsPressing;
   if(quiet&&!idle){next=DateTime.MinValue;probeAfter=0;annotation.Wake();}
   quiet=idle;
   int interval=!layoutPause.Active&&DateTime.Now<movingUntil?15:30;
   if(clock.Interval!=interval)clock.Interval=interval;
   CheckLayout(h);
   if(dotPage!=null||layoutPause.Active)return;
   bool letThrough=avoid.Checked&&view!=null&&view.Valid&&(view.Heads.Count>0||view.OfferList)&&view.Current.Handle==h&&annotation.HideFor(view.Current,Visible?Bounds:Rectangle.Empty,ticks.Visible?ticks.Bounds:Rectangle.Empty,down!=null||navigating,quiet);
   if(letThrough!=yielding){
     yielding=letThrough;
     if(yielding){Hide();ticks.Hide();down=null;tip.Hide(this);tipIndex=-1;}else Fit();
     Stats("annotation-avoidance="+yielding+" visible="+Visible+" ticks="+ticks.Visible);
   }
   if(metrics!=null&&DateTime.Now>=reportAt){
    reportAt=DateTime.Now.AddSeconds(3);
    try{File.WriteAllText(metrics+".cost",annotation.Cost()+" hidden="+yielding+" visible="+Visible+" railVisible="+ticks.Visible+" scans="+fullReads+" tableChange="+lightReflows+" clicks="+clickCount+" selected="+oldActive+" cachedSteps="+cachedSteps+" headingPaints="+headingPaints+" quickResumes="+quickResumes+" drags="+dragCount+" resets="+resetCount+" resetUs="+lastResetUs+" scansDueToReset="+resetScans,Encoding.UTF8);}catch{}
   }
   if(busy||navigating||ticks.IsPressing||down!=null||DateTime.Now<next)return;
   if(DateTime.Now>=movingUntil)next=DateTime.Now.AddMilliseconds(quiet?320:48);
   var prior=view;var before=sample;var snap=source.Items;int epoch=generation;
   if(prior!=null&&source.Matched&&Outline.Waiting(snap)&&!Object.ReferenceEquals(snap,lastData)&&prior.Heads.Count>0){
     var sc=prior.Current.Scroll;
     double d=sc.Distance();double pos=d>0?sc.Percent-prior.Current.DisplayShift*100/d:sc.Percent;
     if(Outline.NearEnd(pos,sc.View,sc.Box.Height,prior.Current.Dpi)){
       Hide();tip.Hide(this);Unlock();sections.Reset();index=null;
     }
   }
   var reuse=pendingSnapshot!=null&&pendingSnapshot.Handle==h&&pendingSnapshot.Frame.Width==now.Width&&pendingSnapshot.Frame.L==now.L&&pendingSnapshot.Frame.T==now.T&&pendingSnapshot.Frame.Height==now.Height&&(DateTime.Now-pendingSnapshotAt).TotalMilliseconds<600?pendingSnapshot:null;
   pendingSnapshot=null;
   ScrollIndex localIndex=index;int selectedBefore=oldActive;bool locked=pendingId>=0;
   double controlY=annotation.ActiveControlY;
   bool appending=prior!=null&&prior.Bound&&source.Matched&&boundSerial==source.Serial&&
     !Object.ReferenceEquals(snap,lastData)&&Outline.AppendedPrompt(lastData,snap);
   bool fast=DateTime.Now<rescan&&prior!=null&&prior.Current.Handle==h&&(Object.ReferenceEquals(snap,lastData)||appending);
   bool returning=restored;bool inspect=returning||appending||DateTime.Now>=peek;
   if(inspect)peek=DateTime.Now.AddMilliseconds(540);
   busy=true;
   ThreadPool.QueueUserWorkItem(o=>{
    try{
     Scan s=null;double delta=0;bool shift=false;bool pageChanged=false,widgetChange=false;double pivot=0,growth=0;
     if(fast){
       var origin=prior.Current;
       if(inspect&&!origin.SamePage()){
        if(origin.Pane!=null&&!origin.Pane.Matches()){
          if(!IsDisposed)BeginInvoke((Action)(()=>{
            busy=false;
            if(epoch==generation&&!position.Armed&&prior==view){
              PauseLayout(origin.Pane,"resizing");view=null;sample=null;index=null;
            }
          }));
          return;
        }
        fast=false;pageChanged=true;
        if(!IsDisposed)BeginInvoke((Action)(()=>{
          if(epoch==generation&&!position.Armed){ticks.Hide();Hide();tip.Hide(this);view=null;sample=null;rescan=DateTime.MinValue;}
        }));
       }
       if(fast){
        double pc,size;
        if(origin.Scroll.Read(out pc,out size,inspect||!Double.IsNaN(controlY))){
          bool atPending=Outline.Waiting(snap)&&source.Matched&&Outline.NearEnd(pc,size,origin.Scroll.Box.Height,origin.Dpi);
          if(atPending&&prior.Active==snap.Length-1&&prior.Heads.Count==0&&!returning){
            // The viewport is following the same unfinished reply. Growth in
            // streamed text has no title to resolve until a final answer arrives.
            busy=false;return;
          }
          if(appending&&!atPending){
            fast=false;
          }else if(atPending&&prior.Active!=snap.Length-1){
            var after=origin.Scroll.Reflow(pc,size);
            delta=(origin.Scroll.Percent*origin.Scroll.Distance()-pc*after.Distance())/100.0;
            s=origin.Shift(delta);s.Scroll=after;shift=true;
          }
          else if(Math.Abs(size-origin.Scroll.View)>(Double.IsNaN(controlY)?.003:.000005)){
            var after=origin.Scroll.Reflow(pc,size);
            growth=after.Distance()-origin.Scroll.Distance();
            double oldOffset=origin.Scroll.Percent*origin.Scroll.Distance()/100;
            delta=oldOffset-pc*after.Distance()/100;
            bool eligible=!Double.IsNaN(controlY)&&Math.Abs(delta-origin.DisplayShift)<origin.Scroll.Box.Height*.65&&Math.Abs(growth)<origin.Scroll.Box.Height*1.25;
            if(eligible){
              var areas=origin.ContentControls.Where(r=>r.Top<=controlY-origin.DisplayShift&&r.Bottom>=controlY-origin.DisplayShift&&r.Height>=36*origin.Dpi).OrderByDescending(r=>r.Height).ToList();
              if(areas.Count>0){
                double boundary=areas[0].Bottom-1;
                pivot=boundary-origin.Scroll.Box.Top+oldOffset;
                s=origin.Shift(delta,boundary,growth);s.Scroll=after;
                shift=true;widgetChange=true;
              }else fast=false;
            }else fast=false;
          }
          else{
            delta=(origin.Scroll.Percent-pc)*origin.Scroll.Distance()/100.0;
            if(Outline.Waiting(snap)&&prior.Active==snap.Length-1&&!atPending&&
                Outline.NearEnd(origin.Scroll.Percent,origin.Scroll.View,origin.Scroll.Box.Height,origin.Dpi)){
              // On scrolling back, refresh text that may have been recycled.
              fast=false;
            }else if(Math.Abs(delta-origin.DisplayShift)<.9){
              if(!returning){busy=false;return;}
              BeginInvoke((Action)(()=>{busy=false;if(generation==epoch&&view==prior&&Native.GetForegroundWindow()==h&&!position.Armed){restored=false;quickResumes++;Fit();}}));
              return;
            }
            int at;
            if(fast&&localIndex!=null&&localIndex.TryFind(delta,selectedBefore,out at)){
              double scrollPc=pc;
              BeginInvoke((Action)(()=>FastStep(prior,epoch,delta,scrollPc,at,locked)));
              return;
            }
            if(fast){s=origin.Shift(delta);shift=true;}
          }
        }else if(!appending&&before!=null){
          var yy=PageScroll.TopOf(before);
          if(!Double.IsNaN(yy)){
            delta=yy-before.Box.Top;
            if(Math.Abs(delta)<1&&!returning){busy=false;return;}
            s=origin.Shift(delta);shift=true;
          }
        }
       }
     }
     bool fresh=s==null;
     if(fresh){
       // Avoid running an expensive accessibility walk for every chunk of a
       // streaming answer. A newly bound transcript can use the recent geometry.
       var age=(DateTime.Now-capturedAt).TotalMilliseconds;
       if(reuse!=null&&reuse.SamePage())s=reuse;
       else if(!pageChanged&&prior!=null&&prior.Current.Handle==h&&DateTime.Now<rescan&&age<690&&!returning){
         if(!Object.ReferenceEquals(snap,lastData)&&prior.Current.SamePage()&&Math.Abs(prior.Current.DisplayShift)<1){
           s=prior.Current;
         }else{busy=false;return;}
       }else{
         s=Scan.Capture(h,!pageChanged&&prior!=null?prior.Current:null);capturedAt=DateTime.Now;fullReads++;
         if(s.InDot||s.Result=="changed-page"){
           if(!IsDisposed)BeginInvoke((Action)(()=>{
             busy=false;
             if(epoch==generation&&h==last)ChangeDocument(s.InDot?s.Document:null);
           }));
           return;
         }
         if(s.Pane!=null&&(s.Result==ChatViewport.Panel||s.Result==ChatViewport.Narrow||!s.Pane.Matches())){
           string why=s.Result==ChatViewport.Panel||s.Result==ChatViewport.Narrow?s.Result:"resizing";
           if(!IsDisposed)BeginInvoke((Action)(()=>{
             busy=false;
             if(generation==epoch&&!position.Armed&&h==last)PauseLayout(s.Pane,why);
           }));
           return;
         }
         if(s.Result=="ok"&&epoch==generation){
           if(prior!=null&&!s.Labels.Take(2).SequenceEqual(prior.Current.Labels.Take(2)))pageChanged=true;
           source.Header(s.Labels);
         }
       }
     }
     var dataState=source.State;var snapshot=dataState.items;var serial=dataState.serial;
     if(shift&&!Object.ReferenceEquals(snapshot,snap)){busy=false;next=DateTime.MinValue;return;}
     int previous=prior!=null&&!pageChanged&&Object.ReferenceEquals(snapshot,lastData)?prior.Active:-1;
     bool exact=dataState.matched&&!pageChanged;
     Outline layout;
     bool sameLock=prior!=null&&pendingId>=0&&pendingArticle==prior.Active&&pendingId<prior.Heads.Count&&prior.Heads[pendingId].Key==pendingName;
     bool drift=!Double.IsNaN(landing)&&Math.Abs(s.Scroll.Percent-landing)*s.Scroll.Distance()/100.0>16*s.Dpi;
     if(drift&&sameLock){
       double y=PageScroll.TopOf(prior.Heads[pendingId].Hit);
       if(!Double.IsNaN(y)&&s.Scroll.Node!=null&&Math.Abs(y-Landing.Y(s))<12*s.Dpi)drift=false;
     }
     bool pendingAtBottom=Outline.Waiting(snapshot)&&exact&&Outline.NearEnd(s.Scroll.Percent,s.Scroll.View,s.Scroll.Box.Height,s.Dpi);
     if(pendingAtBottom&&prior!=null&&prior.Active!=snapshot.Length-1)widgetChange=false;
     bool keep=!pendingAtBottom&&sameLock&&!pageChanged&&Object.ReferenceEquals(snapshot,lastData)&&(!drift||DateTime.Now<guardUntil);
     if(shift&&(keep||widgetChange)){
       layout=prior; // User chose this destination. No need to identify it again.
     }else{
       layout=Outline.Create(s,snapshot,previous,exact);
     }
     if(IsDisposed)return;
     BeginInvoke((Action)(()=>{
      busy=false;
      if(generation!=epoch||position.Armed||down!=null||ticks.IsPressing||navigating)return;
      if(source.State.binding!=dataState.binding){HideNavigation();next=rescan=DateTime.MinValue;return;}
      next=DateTime.Now;lastData=snapshot;boundSerial=serial;restored=false;
      if(s.Result=="COMException"||s.Result=="ElementNotAvailableException"){HideNavigation();rescan=DateTime.MinValue;next=DateTime.Now.AddMilliseconds(240);return;}
      if(pageChanged){
         // Reuse the geometry just captured for the new chat. Wait for its own
         // index before exposing any question text from the preceding chat.
         rescan=DateTime.MaxValue;next=DateTime.Now.AddMilliseconds(95);
         view=null;sample=null;sections.Reset();Unlock();ticks.Hide();Hide();
         if(s.Result=="ok"){pendingSnapshot=s;pendingSnapshotAt=DateTime.Now;}
         return;
      }
      if(fresh)rescan=DateTime.MaxValue;
      index=null;if(shift)movingUntil=DateTime.Now.AddMilliseconds(900);
      // A window with recycled, off-screen nodes may have no cached text here.
      if(shift&&!keep&&!widgetChange&&!pendingAtBottom&&(!layout.Bound||!layout.Valid||!s.Elements.Any(x=>x.Visible&&x.Box.Left>s.BodyX-20*s.Dpi&&x.Box.Left<s.BodyEnd&&x.Key.Length>4))){
        rescan=DateTime.MinValue;return;
      }
      if(shift&&widgetChange){
        // The same active answer, title tree and selected row stay mounted.
        // Just rebase offsets below the resized block. No table text is read.
        layout.Current=s;sections.Reflow(pivot,growth,s.Scroll.Distance());
        if(pendingId>=0)landing=s.Scroll.Percent;
        jumpMap.Reflow(pivot,growth,s);sample=s.Sample();index=ScrollIndex.Build(layout);lightReflows++;return;
      }
      if(shift&&keep){layout.Current=s;}
      sample=s.Sample();
      if(s.Scroll.Node==null&&sample==null){next=DateTime.Now.AddMilliseconds(900);rescan=DateTime.MinValue;}
      if(pause.Checked||h!=Native.GetForegroundWindow()||last!=h||!layout.Valid){
        if(Visible)Hide();if(ticks.Visible)ticks.Hide();view=h==last&&s.Result=="ok"?layout:null;
        if(view==null)next=DateTime.Now.AddMilliseconds(s.Result=="no-chat"?420:850);return;
      }
      if(layout.Zoom!=scale)SetScale(layout.Zoom);
      bool changed=view==null||view.Active!=layout.Active||view.Heads.Count!=layout.Heads.Count;
      if(keep&&pendingId<layout.Heads.Count&&layout.Heads[pendingId].Key==pendingName){
         foreach(var t in layout.Heads)t.Selected=t.Index==pendingId;
         if(double.IsNaN(landing)||DateTime.Now<guardUntil)landing=s.Scroll.Percent;
      }else if(pageChanged||drift||changed)Unlock();
      if(pageChanged)sections.Reset();
      sections.Apply(layout,fresh,keep?pendingId:-1);
      if(fresh)jumpMap.Observe(layout);
      view=layout;index=ScrollIndex.Build(layout);if(questions&&!view.OfferList)questions=false;
      int active=Rows.FindIndex(x=>x.Selected);
      bool isHover=Visible&&Bounds.Contains(Cursor.Position);
      if(changed||active!=oldActive){
        oldActive=active;
        if((!isHover||changed)&&DateTime.Now>lastWheel.AddMilliseconds(900)){
          if(changed||active<first||active>=first+MaxRows)first=Math.Max(0,active-Math.Max(1,MaxRows/3));
        }
      }
      if(metrics!=null)Stats(s.Metrics()+" customMarks="+layout.Questions.Count+" available="+layout.Questions.Count(t=>t.Hit!=null)+" rail="+layout.Rail.Bounds.ToString()+" covers="+layout.Rail.CoversHost+" capacity="+layout.Rail.Capacity+string.Format(" bound={0} list={1} toc={2} mapped={3} active={4} selected={5} fresh={6} scans={7} identified={8} primary={9} headers={10} supplement={11} clicks={12} click={13}",layout.Bound,layout.List.Count,layout.Heads.Count,layout.Heads.Count(t=>t.Hit!=null),layout.Active,active,fresh,fullReads,exact,source.Primary,s.Labels.Count,layout.OfferList,clickCount,lastClick));
      Fit();
     }));
    }catch(Exception ex){Stats("state="+ex.GetType().Name);busy=false;next=DateTime.Now.AddMilliseconds(260);rescan=DateTime.MinValue;}
   });
  }
  void FastStep(Outline prior,int epoch,double delta,double pc,int selected,bool locked){
    busy=false;
    if(IsDisposed||position.Armed||navigating||down!=null||ticks.IsPressing||generation!=epoch||view!=prior||view==null||last!=prior.Current.Handle)return;
    next=DateTime.MinValue;movingUntil=DateTime.Now.AddMilliseconds(420);
    prior.Current.DisplayShift=delta;cachedSteps++;
    if(restored){restored=false;quickResumes++;Fit();}
    if(locked&&pendingId>=0){
     if(double.IsNaN(landing)||DateTime.Now<guardUntil){landing=pc;return;}
     if(Math.Abs(pc-landing)*prior.Current.Scroll.Distance()/100<16*scale)return;
     Unlock();
    }
    if(selected==oldActive||selected<0||selected>=prior.Heads.Count)return;
    int prev=oldActive;
    if(prev>=0&&prev<prior.Heads.Count)prior.Heads[prev].Selected=false;
    else foreach(var r in prior.Heads)r.Selected=false;
    prior.Heads[selected].Selected=true;sections.Select(selected);oldActive=selected;
    if(!Visible||compact)return;
    headingPaints++;
    if(!Bounds.Contains(Cursor.Position)&&DateTime.Now>lastWheel.AddMilliseconds(900)&&(selected<first||selected>=first+MaxRows)){
      first=Math.Min(Math.Max(0,prior.Heads.Count-MaxRows),Math.Max(0,selected-MaxRows/3));
      Invalidate();
    }else{
      if(prev>=first&&prev<first+MaxRows)Invalidate(new Rectangle(0,header+(prev-first)*row,Width,row));
      if(selected>=first&&selected<first+MaxRows)Invalidate(new Rectangle(0,header+(selected-first)*row,Width,row));
    }
  }
  void Jump(Target target){
    if(dotPage!=null||layoutPause.Active||restored||position.Armed||navigating||view==null||!view.Valid||Native.GetForegroundWindow()!=view.Current.Handle)return;
    var current=view;int epoch=++generation;clickCount++;navigating=true;lastClick="requested";note=null;
    if(!target.Message){
      pendingId=target.Index;pendingArticle=view.Active;pendingName=target.Key;landing=double.NaN;
      int before=oldActive;
      if(before>=0&&before<view.Heads.Count)view.Heads[before].Selected=false;
      target.Selected=true;
      sections.Select(target.Index);oldActive=target.Index;guardUntil=DateTime.Now.AddMilliseconds(210);
      InvalidateEntry(before);InvalidateEntry(target.Index);Update();
    }else Unlock();
    ThreadPool.QueueUserWorkItem(o=>{
     MoveResult result=target.Question?jumpMap.Jump(current,target,()=>epoch==generation&&Native.GetForegroundWindow()==current.Current.Handle&&Object.ReferenceEquals(current.Data,source.Items)):PageScroll.Jump(current,target);
     if(IsDisposed)return;
     BeginInvoke((Action)(()=>{
       navigating=false;
       if(generation!=epoch)return;
       if(!result.Issued&&!result.Moved){Unlock();Alert(target.Question?"问题未加载 · 右键可复制":"未能定位 · 右键可复制文字");rescan=DateTime.MinValue;}
       else if(target.Message){
         questions=false;first=0;
         if(result.Result=="first"||result.Result=="cached"||result.Result.StartsWith("loaded-",StringComparison.Ordinal))rescan=DateTime.MinValue;
       }
       if(result.Moved)landing=current.Current.Scroll.Percent;
       guardUntil=DateTime.Now.AddMilliseconds(180);next=DateTime.MinValue;movingUntil=DateTime.Now.AddMilliseconds(750);
       if(metrics!=null)Stats("clicked="+clickCount+" target="+target.Index+" method="+result.Result+" scans="+fullReads);
       if(target.Message&&!result.Issued&&!result.Moved)Fit();
     }));
     if(!result.Issued||metrics==null)return;
     Thread.Sleep(140);
     if(IsDisposed||epoch!=generation)return;
     double early=PageScroll.TopOf(target.Hit),newPos,sz;
     bool have=current.Current.Scroll.Read(out newPos,out sz);
     if(!IsDisposed)BeginInvoke((Action)(()=>{if(epoch==generation&&pendingId==target.Index&&have&&double.IsNaN(landing))landing=newPos;}));
     Thread.Sleep(340);
     if(IsDisposed||epoch!=generation)return;
     double settled=PageScroll.TopOf(target.Hit);
     lastClick=result.Result+" index="+target.Index+" y="+Math.Round(result.Top)+" first="+Math.Round(early)+" settled="+Math.Round(settled);
     if(metrics!=null)Stats("clicks="+clickCount+" "+lastClick+" scans="+fullReads);
    });
  }

  void Alert(string s){note=s;noticeUntil=DateTime.Now.AddSeconds(4);Fit();}
  List<Target> Rows{get{return view==null?new List<Target>():questions?view.List:view.Heads;}}
  int MaxRows{get{return view==null?0:Math.Max(1,(view.Height-header-pad)/row);}}
  Rectangle AllowedArea(){
   if(view==null)return Rectangle.Empty;
   var current=view.Current;
   var screen=Screen.FromHandle(current.Handle).WorkingArea;
   return Placement.Area(view,screen);
  }
  void QueueFit(){
    if(IsDisposed||!IsHandleCreated)return;
    BeginInvoke((Action)(()=>{if(!IsDisposed&&!suspended&&!pause.Checked&&view!=null&&Native.GetForegroundWindow()==view.Current.Handle)Fit();}));
  }
  static bool PutText(string text){
    try{Clipboard.SetDataObject(text,true,1,10);return true;}catch{return false;}
  }
  void CopyText(string text){if(!PutText(text))Alert("剪贴板正在使用，请重试");}
  void ResetPosition(){
   long start=Stopwatch.GetTimestamp();int scans=fullReads;
   // Relocating this overlay neither changes host geometry nor scrolls the chat.
   if(position.Armed){position.Cancel();Capture=false;tip.Active=true;}
   if(canPlace&&Location!=defaultPoint)Location=defaultPoint;
   position.Reset();
   hover=tipIndex=-1;
   if(Visible){tip.Hide(this);InvalidateEntry(-1);}
   if(!canPlace&&view!=null&&view.Valid)QueueFit();
   resetCount++;resetScans+=fullReads-scans;
   lastResetUs=(Stopwatch.GetTimestamp()-start)*1000000L/Stopwatch.Frequency;
  }
  void CancelDrag(){
   if(!position.Armed)return;
   position.Cancel();down=null;downHeader=false;
   if(Capture)Capture=false;
   tip.Active=true;Cursor=Cursors.Default;
   if(Visible&&Native.GetForegroundWindow()==last)Fit();
  }
  protected override void OnMouseCaptureChanged(EventArgs e){
   base.OnMouseCaptureChanged(e);
   if(!releasing&&!Capture&&position!=null&&position.Armed){
    if(Control.MouseButtons.HasFlag(MouseButtons.Left))CancelDrag();
    else if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)(()=>{if(position.Armed&&!Capture)CancelDrag();}));
   }
  }
  bool IsExtras(int x){return view!=null&&view.Bound&&Width>D(179)&&x>Width-D(83)&&x<=Width-D(36);}
  int ResetRight{get{return view!=null&&view.Bound&&Width>D(179)?Width-D(84):Width-D(36);}}
  bool ShowReset{get{return position.Custom&&ResetRight>D(125);}}
  bool IsReset(int x){return ShowReset&&x>=ResetRight-D(32)&&x<ResetRight;}
  bool IsGrip(int x,int y){return y>=0&&y<header&&x>=0&&x<Width-D(36)&&!IsExtras(x)&&!IsReset(x);}
  void Fit(bool localOnly=false){
   if(position.Armed||view==null||!view.Valid)return;
   if(dotPage!=null||layoutPause.Active||restored||suspended||yielding||popupHidden||pause.Checked){ticks.Hide();Hide();return;}
   if(Native.GetForegroundWindow()!=view.Current.Handle){if(menu.Visible||ticks.MenuVisible)return;ticks.Hide();Hide();return;}
   if(!localOnly)ticks.Render(view,dark,!view.OfferList||!useRail.Checked);
   int count=Rows.Count;
   if(!view.HasTitleSpace||(count==0&&note==null)){canPlace=false;if(Visible)Hide();return;}
   first=Math.Min(Math.Max(0,count-MaxRows),Math.Max(0,first));
   var h=header+(compact?0:Math.Min(MaxRows,count)*row+((note!=null||count==0)?D(32):D(7)));
   var area=localOnly&&!lastArea.IsEmpty?lastArea:AllowedArea();lastArea=area;
   if(area.Width<view.Width||area.Height<header){canPlace=false;Hide();return;}
   if(h>area.Height){
     int can=Math.Max(0,(area.Height-header-D(7))/row);
     h=Math.Min(area.Height,header+can*row+D(7));
   }
   var size=new Size(view.Width,h);
   defaultPoint=Placement.FitPoint(area,size,new Point(view.X,view.Y));canPlace=true;
   var bounds=new Rectangle(position.Resolve(area,size,scale,defaultPoint),size);
   if(bounds!=Bounds)Bounds=bounds;
   if(!Visible)Show();Invalidate();
  }
  void ViewerFailed(){
    try{if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)(()=>{
       if(tray!=null)tray.ShowBalloonTip(3500,"扩展记录未能打开","独立窗口没有完成启动，请重新打开扩展记录。",ToolTipIcon.Warning);
    }));}catch(InvalidOperationException){}
  }
  bool extrasPending;
  void LogDetails(string status){
    if(metrics==null)return;
    try{File.AppendAllText(metrics+".details",DateTime.Now.ToString("HH:mm:ss.fff")+" "+status+Environment.NewLine,Encoding.UTF8);}catch{}
  }
  void OpenExtras(){
   if(dotPage!=null||extrasPending||IsDisposed||!IsHandleCreated)return;
   bool bound=!layoutPause.Active&&!restored&&source.Matched&&boundSerial==source.Serial&&view!=null&&view.Bound&&view.Current!=null&&(!suspended||(DateTime.Now-retiredAt).TotalSeconds<15);
    int expected=source.Serial;
    IntPtr target=view!=null?view.Current.Handle:IntPtr.Zero;
    Rectangle screen=target!=IntPtr.Zero?Screen.FromHandle(target).WorkingArea:Screen.FromPoint(Cursor.Position).WorkingArea;
    LogDetails("event=request bound="+bound+" menu="+menu.Visible+" indexed="+(expected>0));
    // Let the right-click menu finish closing before bringing up its own
    // independent top-level window. The auto-hiding outline cannot own it.
    extrasPending=true;
    BeginInvoke((Action)(()=>{
      extrasPending=false;
     if(IsDisposed||Disposing||dotPage!=null)return;
      try{
        if(menu.Visible)menu.Close(ToolStripDropDownCloseReason.ItemClicked);
        ticks.EndMenu();
        bool allowed=bound&&expected>0&&source.Serial==expected;
        if(details!=null&&(!details.Running||details.Serial!=source.Serial||details.Allowed!=allowed)){
          details.Dispose();details=null;
        }
        if(details==null){
          details=new RecordHost(source,allowed,LogDetails,ViewerFailed);
          details.Start();
        }
        details.Present(screen,scale,dark);
      }catch(Exception err){
        LogDetails("event=open-error type="+err.GetType().Name);
        if(details!=null)details.Dispose();
        details=null;
        tray.ShowBalloonTip(3500,"扩展记录未能打开","请在需要查看的本机聊天中重试。错误类型为 "+err.GetType().Name,ToolTipIcon.Warning);
      }
    }));
  }
  void Switch(){
    if(view==null)return;
    if(!view.OfferList){compact=!compact;Fit(true);return;}
    questions=!questions;compact=false;first=Math.Max(0,Rows.FindIndex(n=>n.Selected)-MaxRows/2);Fit();
  }
  protected override void OnMouseWheel(MouseEventArgs e){
   if(position.Armed||view==null||compact||e.Delta==0)return;
   lastWheel=DateTime.Now;down=null;
   int n=Math.Max(0,Math.Min(Math.Max(0,Rows.Count-MaxRows),first-Math.Sign(e.Delta)*Math.Max(1,Math.Abs(e.Delta)/120)*2));
   if(n==first)return;
   first=n;hover=-1;tipIndex=-1;tip.Hide(this);Invalidate(new Rectangle(0,header,Width,Math.Max(0,Height-header)));
  }
  void InvalidateEntry(int i){
   if(i<0){Invalidate(new Rectangle(0,0,Width,header));return;}
   if(i>=first&&i<first+MaxRows)Invalidate(new Rectangle(0,header+(i-first)*row,Width,row));
  }
  protected override void OnMouseMove(MouseEventArgs e){
    if(view==null)return;
    if(position.Armed){
      if((e.Button&MouseButtons.Left)==0)return;
      Point at=position.Move(PointToScreen(e.Location),dragArea,Size,scale);
      if(position.Moving&&Location!=at)Location=at;
      return;
    }
    var grip=IsGrip(e.X,e.Y);
    var cur=grip?Cursors.SizeAll:Cursors.Hand;if(Cursor!=cur)Cursor=cur;
    int i=e.Y<header?(grip?-3:IsExtras(e.X)?-4:IsReset(e.X)?-6:-5):(e.Y-header)/row+first;
    if(hover!=i){int previous=hover;hover=i;InvalidateEntry(previous);InvalidateEntry(i);}
    if(i==tipIndex)return;tipIndex=i;
    if(i>=0&&i<Rows.Count)tip.SetToolTip(this,Rows[i].Name+(Rows[i].Hit==null?"\n此段未在当前页面中加载。右键可复制文字。":""));
    else tip.SetToolTip(this,grip?"按住拖动目录 · 右键恢复默认位置":IsExtras(e.X)?"打开扩展记录":IsReset(e.X)?"恢复目录默认位置":compact?"展开目录":"收起目录");
  }
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);down=null;downHeader=false;
   if(e.Button!=MouseButtons.Left||view==null)return;
   downPoint=PointToScreen(e.Location);downHeader=e.Y<header;
   if(IsGrip(e.X,e.Y)&&!navigating){
     dragArea=AllowedArea();if(dragArea.IsEmpty)return;
     generation++;position.Press(downPoint,Location);tip.Active=false;hover=-1;tipIndex=-1;
     Cursor=Cursors.SizeAll;Capture=true;
   }else if(!downHeader){int i=(e.Y-header)/row+first;if(i>=0&&i<Rows.Count)down=Rows[i];}
  }
  protected override void OnMouseUp(MouseEventArgs e){
   if(position.Armed){
     if(e.Button!=MouseButtons.Left){CancelDrag();return;}
     Point pointer=PointToScreen(e.Location);
     Point at=position.Move(pointer,dragArea,Size,scale);
     bool moved=position.Moving;
     if(moved&&Location!=at)Location=at;
     releasing=true;
     bool saved=position.Drop(dragArea,Bounds,scale);
     if(Capture)Capture=false;
     releasing=false;tip.Active=true;tipIndex=-1;down=null;downHeader=false;
     if(view==null)return;
     if(moved){dragCount++;InvalidateEntry(-1);}
     if(!saved)Alert("已移动，本次无法保存位置");
     if(!moved){compact=!compact;Fit(true);}
     next=DateTime.MinValue;
     return;
   }
   if(view==null)return;
   if(e.Button==MouseButtons.Right){
    int pos=e.Y>=header?(e.Y-header)/row+first:-1;
    menuTitle=pos>=0&&pos<Rows.Count?Rows[pos].Name:null;
    tip.Active=false;
    menu.Show(this,e.Location);
    return;
   }
   if(e.Button!=MouseButtons.Left)return;
   var pressed=down;down=null;var pt=PointToScreen(e.Location);
   if(Math.Abs(pt.Y-downPoint.Y)>D(6)||Math.Abs(pt.X-downPoint.X)>D(10))return;
   if(e.Y<header&&downHeader){
      if(IsReset(e.X))ResetPosition();
      else if(IsExtras(e.X))OpenExtras();
      else{compact=!compact;Fit(true);}return;
   }
   int i=(e.Y-header)/row+first;
   if(i<0||i>=Rows.Count)return;
   if(pressed!=null&&Object.ReferenceEquals(Rows[i],pressed))Jump(pressed);
  }
  protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(dark?Color.FromArgb(32,33,35):Color.White);}
  static void Draw(Graphics g,string text,Font font,Color ink,Rectangle box){
    if(box.Width<2)return;
    TextRenderer.DrawText(g,text,font,box,ink,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
  }
  protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);if(view==null)return;var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    Color ink=dark?Color.FromArgb(232,232,232):Color.FromArgb(39,43,44);
    Color gray=dark?Color.FromArgb(169,172,175):Color.FromArgb(104,111,113);
    Color active=dark?Color.FromArgb(127,214,187):Color.FromArgb(12,110,87);
    Color divider=dark?Color.FromArgb(62,65,66):Color.FromArgb(232,235,235);
    Color hoverbg=dark?Color.FromArgb(46,49,50):Color.FromArgb(246,248,248);
    using(var line=new Pen(divider,Math.Max(1,D(0.8))))using(var secondary=new Pen(gray,Math.Max(1,D(1.25))))using(var spot=new SolidBrush(active))using(var hoverBrush=new SolidBrush(hoverbg)){
      int mid=header/2;
      if(hover==-4||hover==-5||(hover==-6&&ShowReset)){
        int x=hover==-4?Width-D(84):hover==-6?ResetRight-D(31):Width-D(33);int w=hover==-4?D(44):D(29);
        using(var bg=new SolidBrush(dark?Color.FromArgb(43,65,59):Color.FromArgb(231,244,239)))
        using(var rect=ReaderMenu.Round(new RectangleF(x,mid-D(13),w,D(26)),D(6)))g.FillPath(bg,rect);
      }
      using(var dots=new SolidBrush(gray)){
       for(int j=-1;j<=1;j++)for(int i=0;i<2;i++)g.FillEllipse(dots,pad+D(1+5*i),mid+D(5*j)-D(1.15),Math.Max(2,D(2.3)),Math.Max(2,D(2.3)));
      }
      string title=questions?"全部问答":"回答目录";
      int titleEnd=ShowReset?ResetRight-D(33):ResetRight;
      Draw(g,title,bold,ink,new Rectangle(pad+D(23),0,titleEnd-pad-D(23),header));
      if(ShowReset)ReaderMenu.DrawIcon(g,Symbol.Reset,hover==-6?active:gray,ResetRight-D(25),mid-D(9),D(18));
      
      if(view.Bound&&Width>D(179))Draw(g,"扩展",small,hover==-4?active:gray,new Rectangle(Width-D(80),0,D(42),header));
      int ax=Width-D(18),dy=compact?1:-1;
      g.DrawLines(secondary,new[]{new Point(ax-D(4),mid-D(2)*dy),new Point(ax,mid+D(2)*dy),new Point(ax+D(4),mid-D(2)*dy)});
      if(compact)return;
      var rows=Rows;int n=Math.Min(rows.Count-first,MaxRows);
      if(n>0)g.DrawLine(line,pad,header+D(4),pad,header+n*row-D(4));
      for(int j=0;j<n;j++){
        int y=header+j*row;
        if(y+row<=e.ClipRectangle.Top||y>=e.ClipRectangle.Bottom)continue;
        Target v=rows[first+j];int inset=D(25+Math.Min(3,v.Level)*13);
        if(j+first==hover)g.FillRectangle(hoverBrush,pad+D(3),y,Width-pad-D(4),row);
        if(v.Selected)g.FillRectangle(spot,pad-D(1),y+D(5),D(2.5),row-D(10));
        if(questions){Draw(g,v.Question?"问":"答",small,v.Selected?active:gray,new Rectangle(inset,y,D(24),row));inset+=D(23);}
        Draw(g,v.Name,v.Selected?bold:main,v.Selected?active:(v.Level>0?gray:ink),new Rectangle(inset,y,Width-inset-pad,row));
      }
      if(rows.Count>n){int ymax=Math.Max(6,n*row);g.FillRectangle(hoverBrush,Width-D(3),header,D(2),ymax);g.FillRectangle(spot,Width-D(3),header+(int)(ymax*(double)first/rows.Count),Math.Max(1,D(1.5)),Math.Max(D(5),ymax*n/rows.Count));}
      if(note!=null)Draw(g,note,small,gray,new Rectangle(pad,header+n*row,Width-pad*2,D(32)));
    }
  }
  protected override void OnFormClosed(FormClosedEventArgs e){ticks.Close();ticks.Dispose();if(details!=null)details.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();tip.Dispose();clock.Stop();clock.Dispose();position.Dispose();source.Dispose();base.OnFormClosed(e);Application.ExitThread();}
}
class App {
 [STAThread]static void Main(string[] args){
   try{Native.SetProcessDpiAwarenessContext((IntPtr)(-4));}catch{}
   var key=@"Local\DialogueReader_Margin_"+Process.GetCurrentProcess().SessionId;
   bool created=false;
   using(var flag=new EventWaitHandle(false,EventResetMode.AutoReset,key,out created)){
     if(args.Contains("--stop")){if(!created)flag.Set();return;}
     if(!created){flag.Set();Thread.Sleep(420);}
     Application.EnableVisualStyles();
     Application.SetCompatibleTextRenderingDefault(false);
     string stats=null;
     if(args.Contains("--metrics"))stats=Path.Combine(Path.GetTempPath(),"dialogue-reader-layout-"+Process.GetCurrentProcess().Id+".txt");
     using(var app=new MarginForm(stats,flag))Application.Run();
   }
 }
}
}
