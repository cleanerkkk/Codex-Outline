using System;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Text;
namespace SideRead {
 internal sealed class DetailWindow:Form{
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  readonly IRecordSource source;
  int seq=-1,stamp;
  readonly ComboBox mode=new ComboBox(),records=new ComboBox();
  readonly TextBox output=new TextBox();
  readonly Button reveal=new Button(),retry=new Button();
  readonly Label info=new Label();
  readonly Timer status=new Timer{Interval=120};
  bool clear,raw,loading,stale,closing,initialized,openedWithFocus;
  readonly float scale;
  readonly Action<string> trace;
  DateTime releaseAt,startedAt,recordAt,showCheckAt=DateTime.MaxValue;
  string state="new";
  public bool InCurrentChat{get{return !stale&&stamp==source.Serial;}}
  int D(double v){return (int)Math.Round(v*scale);}
  public DetailWindow(IRecordSource s,float zoom,bool dark,Action<string> report){
   source=s;stamp=s.Serial;scale=Math.Max(1,Math.Min(4,zoom));trace=report;
   Text="对话阅读 · 扩展记录";StartPosition=FormStartPosition.Manual;
   AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=true;MinimizeBox=MaximizeBox=true;
   try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
   Font=new Font("Microsoft YaHei UI",13f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
   MinimumSize=new Size(Math.Min(D(400),680),Math.Min(D(272),480));
   Size=new Size(D(780),D(568));
   mode.DropDownStyle=records.DropDownStyle=ComboBoxStyle.DropDownList;
   mode.AccessibleName="记录类型";records.AccessibleName="工具记录";
   mode.Items.AddRange(new object[]{"工具日志","项目规则","公开进度"});
   records.MaxDropDownItems=12;
   output.ReadOnly=true;output.Multiline=true;output.ScrollBars=ScrollBars.Vertical;
   output.BorderStyle=BorderStyle.FixedSingle;output.WordWrap=true;output.MaxLength=0;
   output.AccessibleName="记录详情";output.Font=new Font("Consolas",14f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
   info.AutoEllipsis=true;info.TextAlign=ContentAlignment.MiddleLeft;
   retry.Text="重新加载";retry.AccessibleName=retry.Text;
   reveal.Text="仅本条显示原文";reveal.Visible=false;
   foreach(var b in new[]{reveal,retry}){b.FlatStyle=FlatStyle.Flat;b.Cursor=Cursors.Hand;b.FlatAppearance.BorderSize=1;}
   mode.SelectedIndexChanged+=(o,e)=>{if(!clear)LoadCategory();};
   records.SelectedIndexChanged+=(o,e)=>{if(!clear)RequestLog(false);};
   reveal.Click+=(o,e)=>RequestLog(!raw);
   retry.Click+=(o,e)=>Reload();
   Controls.AddRange(new Control[]{mode,records,output,info,retry,reveal});Resize+=(o,e)=>Place();
   source.Response+=OnReply;
   status.Tick+=(o,e)=>CheckState();
   FormClosing+=(o,e)=>{closing=true;status.Stop();};
   FormClosed+=(o,e)=>{Log("closed");source.Response-=OnReply;output.Clear();};
   Activated+=(o,e)=>{openedWithFocus=true;};
   Deactivate+=(o,e)=>{
     if(TopMost&&openedWithFocus&&!closing)TopMost=false;
     // A delayed response may arrive after focus leaves. Invalidate it too.
     if(raw&&!closing){seq=-1;output.Clear();RequestLog(false);}
   };
   KeyPreview=true;KeyDown+=(o,e)=>{
     if(e.KeyCode==Keys.Escape&&!records.DroppedDown&&!mode.DroppedDown){e.SuppressKeyPress=true;Close();}
     if(e.KeyCode==Keys.F5&&retry.Enabled){e.SuppressKeyPress=true;Reload();}
   };
   SetTheme(dark);Place();
  }
  internal void SetTheme(bool night){
    var paper=night?Color.FromArgb(34,38,37):Color.White;var fg=night?Color.FromArgb(232,239,235):Color.FromArgb(32,42,39);
    var sub=night?Color.FromArgb(163,185,176):Color.FromArgb(78,101,92);
    var accent=night?Color.FromArgb(140,220,191):Color.FromArgb(17,111,85);
    BackColor=night?Color.FromArgb(25,28,27):Color.FromArgb(248,250,249);ForeColor=fg;
    foreach(var c in new Control[]{mode,records,output,reveal,retry}){c.BackColor=paper;c.ForeColor=fg;}
    info.ForeColor=sub;
    foreach(var b in new[]{retry,reveal}){b.ForeColor=accent;b.FlatAppearance.BorderColor=night?Color.FromArgb(65,89,80):Color.FromArgb(197,215,208);}
  }
  internal static Rectangle VisibleBounds(Rectangle work,Rectangle prior,Size desired,int pad,bool keep){
    var maxW=Math.Max(1,work.Width-2*pad);var maxH=Math.Max(1,work.Height-2*pad);
    int w=Math.Min(maxW,keep?prior.Width:desired.Width),h=Math.Min(maxH,keep?prior.Height:desired.Height);
    int x=work.Left+(work.Width-w)/2,y=work.Top+(work.Height-h)/2;
    if(keep&&prior.IntersectsWith(work)){
      x=Math.Max(work.Left+pad,Math.Min(work.Right-pad-w,prior.Left));
      y=Math.Max(work.Top+pad,Math.Min(work.Bottom-pad-h,prior.Top));
    }
    return new Rectangle(x,y,w,h);
  }
  internal void Present(Rectangle work,bool allowed){
    if(IsDisposed||closing)return;
    bool first=!initialized;bool restore=WindowState==FormWindowState.Minimized;
    if(restore)WindowState=FormWindowState.Normal;
    if(WindowState==FormWindowState.Normal){
      var b=VisibleBounds(work,Bounds,new Size(D(780),D(568)),D(10),!first);
      if(Bounds!=b)Bounds=b;
    }
    // This is the primary, taskbar-visible window of the standalone viewer.
    openedWithFocus=false;releaseAt=DateTime.UtcNow.AddMilliseconds(1400);
    showCheckAt=DateTime.UtcNow.AddMilliseconds(220);status.Interval=100;
    recordAt=DateTime.UtcNow.AddMilliseconds(900);
    TopMost=true;
    if(!Visible)Show();
    if(!IsWindowVisible(Handle)&&WindowState!=FormWindowState.Minimized)ShowWindow(Handle,1);
    BringToFront();Activate();openedWithFocus=ContainsFocus||GetForegroundWindow()==Handle;
    if(!allowed){initialized=true;stale=true;Stop("当前对话暂时无法匹配，请回到需要查看的对话后重试。","changed");retry.Enabled=mode.Enabled=records.Enabled=false;}
    else if(first){
      initialized=true;clear=true;mode.SelectedIndex=0;clear=false;
      info.Text="正在连接当前对话…";
      StartBusy();
      BeginInvoke((Action)(()=>{if(!closing&&!IsDisposed)LoadCategory();}));
    }else if(!loading&&!raw&&mode.SelectedIndex==0){Reload();}
    status.Start();Log("present");
  }
  void Log(string tag){
    if(trace==null||IsDisposed)return;
    trace("event="+tag+" state="+state+" visible="+Visible+" native="+(IsHandleCreated&&IsWindowVisible(Handle))+" front="+(IsHandleCreated&&GetForegroundWindow()==Handle)+" focus="+ContainsFocus+
          " onScreen="+Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(Bounds))+
          " category="+mode.SelectedIndex+" count="+records.Items.Count+" textLength="+output.TextLength+" loading="+loading);
  }
  void CheckState(){
    if(closing||IsDisposed)return;
    var now=DateTime.UtcNow;
    // A managed WinForms Visible flag can report true when Windows has
    // actually hidden a window. Only recheck a recent explicit open request.
    if(now>=showCheckAt){
      showCheckAt=DateTime.MaxValue;
      if(!closing&&IsHandleCreated&&!IsWindowVisible(Handle)&&WindowState!=FormWindowState.Minimized){
        ShowWindow(Handle,1);Log("native-restore");
      }
    }
    if(TopMost&&now>=releaseAt&&GetForegroundWindow()!=Handle&&!ContainsFocus)TopMost=false;
    if(now>=releaseAt&&!loading&&status.Interval!=420)status.Interval=420;
    if(now>=recordAt){recordAt=DateTime.MaxValue;Log("settled");}
    if((source.Serial<0||stamp!=0&&stamp!=source.Serial)&&!stale){
      stale=true;Stop("聊天已切换，请回到需要查看的对话，重新打开扩展记录。","changed");
      retry.Enabled=mode.Enabled=records.Enabled=false;
      return;
    }
    if(loading&&(now-startedAt).TotalSeconds>5)Stop("读取超时，请点“重新加载”再试。","timeout");
    if(!loading&&stamp==0&&source.Serial>0&&!stale&&state=="connecting"){Reload();}
  }
  void Place(){
    if(WindowState==FormWindowState.Minimized)return;
    int w=ClientSize.Width,h=ClientSize.Height,p=D(14),gap=D(9);
    int hh=Math.Max(mode.PreferredHeight,D(32));
    int a=Math.Min(D(130),Math.Max(85,(w-2*p)/3)),button=Math.Min(D(102),Math.Max(62,w/4));
    int top=p+hh+gap;
    mode.SetBounds(p,p,a,hh);
    records.SetBounds(p+a+gap,p,Math.Max(10,w-2*p-2*gap-a-button),hh);
    retry.SetBounds(w-p-button,p,button,hh);
    int notice=Math.Max(info.Font.Height+D(7),D(30)),toggle=Math.Min(D(136),w/2);
    info.SetBounds(p,top,Math.Max(10,w-2*p-(reveal.Visible?toggle+gap:0)),notice);
    reveal.SetBounds(w-p-toggle,top,toggle,notice);
    int y=top+notice+gap;
    output.SetBounds(p,y,Math.Max(10,w-2*p),Math.Max(10,h-y-p));
  }
  void StartBusy(){
   state="loading";loading=true;startedAt=DateTime.UtcNow;info.Text="正在读取本机记录…";retry.Enabled=false;
  }
  void Stop(string message,string reason){
   loading=false;raw=false;seq=-1;state=reason;retry.Enabled=true;info.Text=message;reveal.Visible=false;output.Text=message;
   if(reason=="changed"){clear=true;records.Items.Clear();clear=false;}
   Place();Log(reason);
  }
  void Reload(){
    if(stale||closing)return;
    if(stamp==0&&source.Serial>0)stamp=source.Serial;
    if(!InCurrentChat){CheckState();return;}
    LoadCategory();
  }
  void LoadCategory(){
    if(closing||stale||mode.SelectedIndex<0)return;
    seq=-1;output.Clear();raw=false;reveal.Visible=false;records.Visible=mode.SelectedIndex==0;
    if(stamp<=0){Stop("当前对话还没准备好，连接后会自动加载。","connecting");return;}
    if(!InCurrentChat){CheckState();return;}
    StartBusy();Place();
    seq=source.Request(stamp,mode.SelectedIndex==0?"list":mode.SelectedIndex==1?"rules":"talk","",false);
    if(seq<0)Stop("无法连接本机索引，请重新加载或重启对话阅读。","offline");
  }
  void RequestLog(bool show){
    if(stale||closing)return;
    var entry=records.SelectedItem as ToolLabel;if(entry==null)return;
    if(!InCurrentChat){CheckState();return;}
    seq=-1;raw=show;output.Clear();reveal.Visible=false;StartBusy();Place();
    seq=source.Request(stamp,"log",entry.id,raw);
    if(seq<0)Stop("工具记录读取失败，请重新加载。","offline");
  }
  void OnReply(MoreData response){
    if(closing||IsDisposed||!IsHandleCreated||response==null)return;
    if(response.body!=null)response.body=response.body.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\r\n");
    try{
     BeginInvoke((Action)(()=>{
       if(closing||IsDisposed||response.seq!=seq||stale||stamp!=source.Serial)return;
       seq=-1;loading=false;retry.Enabled=true;
       if(response.logs!=null){
        var old=records.SelectedItem as ToolLabel;
        clear=true;records.BeginUpdate();
        try{records.Items.Clear();records.Items.AddRange(response.logs);}finally{records.EndUpdate();clear=false;}
        if(records.Items.Count==0){Stop("这条对话暂时没有工具记录。","empty");return;}
        int idx=old==null?0:Array.FindIndex(response.logs,x=>x.id==old.id);
        records.SelectedIndex=Math.Max(0,idx);
        return;
       }
       if(raw&&!ContainsFocus){RequestLog(false);return;}
       reveal.Visible=response.masked;reveal.Text=raw?"重新遮住":"仅本条显示原文";
       info.Text=response.clipped?"原记录已截断，以下是保存下来的全部文字。":raw?"正在显示原文，请留意凭据。":mode.SelectedIndex==0?"自动遮挡可能遗漏敏感字段，复制前请检查。":"仅本机读取 · 当前对话";
       output.Text=String.IsNullOrEmpty(response.body)?"这条记录没有文字内容。":response.body;
       output.SelectionStart=0;output.ScrollToCaret();Place();state="ready";Log("ready");
     }));
    }catch(InvalidOperationException){}
  }
  protected override void Dispose(bool disposing){
   if(disposing){closing=true;status.Dispose();source.Response-=OnReply;}
   base.Dispose(disposing);
  }
 }
}
