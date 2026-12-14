using System;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Text;
namespace SideRead {
 public class ToolLabel {public string id,label;public override string ToString(){return label;}}
 public class MoreData{public int seq;public ToolLabel[] logs;public string body;public bool masked,clipped;}
 class DetailWindow:Form{
  DataSource source;int seq=-1,stamp;ComboBox mode=new ComboBox(),records=new ComboBox();
  TextBox output=new TextBox();Button reveal=new Button();Label info=new Label();
  bool clear,raw;int u=1;
  public bool InCurrentChat{get{return stamp==source.Serial;}}
  public DetailWindow(DataSource s,float scale){
    source=s;stamp=s.Serial;u=Math.Max(1,(int)Math.Round(scale));
    Text="对话阅读 · 扩展";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);StartPosition=FormStartPosition.CenterScreen;
    var area=Screen.FromPoint(Cursor.Position).WorkingArea;
    AutoScaleMode=AutoScaleMode.None;Size=new Size(Math.Min(area.Width-20,765*u),Math.Min(area.Height-40,590*u));MinimumSize=new Size(420,310);
    Font=new Font("Microsoft YaHei UI",13*u,FontStyle.Regular,GraphicsUnit.Pixel);BackColor=Color.White;
    mode.DropDownStyle=records.DropDownStyle=ComboBoxStyle.DropDownList;
    mode.Items.AddRange(new object[]{"工具日志","项目规则","公开进度"});
    output.ReadOnly=true;output.Multiline=true;output.ScrollBars=ScrollBars.Vertical;output.BorderStyle=BorderStyle.FixedSingle;output.BackColor=Color.White;output.WordWrap=true;
    output.Font=new Font("Consolas",14*u,FontStyle.Regular,GraphicsUnit.Pixel);
    reveal.Text="仅本条显示原文";reveal.Visible=false;reveal.FlatStyle=FlatStyle.Flat;
    info.ForeColor=Color.FromArgb(84,93,90);
    mode.SelectedIndexChanged+=(o,e)=>{if(!clear)LoadCategory();};
    records.SelectedIndexChanged+=(o,e)=>{if(!clear)RequestLog(false);};
    reveal.Click+=(o,e)=>RequestLog(!raw);
    Controls.AddRange(new Control[]{mode,records,output,info,reveal});Resize+=(o,e)=>Place();
    source.Response+=OnReply;
    FormClosed+=(o,e)=>{source.Response-=OnReply;output.Clear();};
    Deactivate+=(o,e)=>{if(raw&&reveal.Visible)RequestLog(false);};
    KeyPreview=true;KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Escape)Close();};
    Shown+=(o,e)=>{Place();BeginInvoke((Action)(()=>{if(!IsDisposed&&mode.SelectedIndex<0)mode.SelectedIndex=0;}));};
  }
  void Place(){
   int w=ClientSize.Width,h=ClientSize.Height,p=14*u;
   mode.SetBounds(p,p,124*u,34*u);records.SetBounds(150*u,p,Math.Max(60,w-165*u),34*u);
   info.SetBounds(p,55*u,Math.Max(50,w-(reveal.Visible?180:24)*u),26*u);
   reveal.SetBounds(w-155*u,47*u,140*u,30*u);
   output.SetBounds(p,85*u,Math.Max(100,w-2*p),Math.Max(50,h-100*u));
  }
  void LoadCategory(){
    output.Clear();raw=false;reveal.Visible=false;records.Visible=mode.SelectedIndex==0;info.Text="仅在本机查看当前聊天记录";
    seq=source.Request(stamp,mode.SelectedIndex==0?"list":mode.SelectedIndex==1?"rules":"talk","",false);if(seq<0)info.Text="对话已切换，请重新打开扩展。";Place();
  }
  void RequestLog(bool show){
    var entry=records.SelectedItem as ToolLabel;if(entry==null)return;
    raw=show;output.Clear();reveal.Visible=false;
    seq=source.Request(stamp,"log",entry.id,raw);if(seq<0)info.Text="对话已切换，请重新打开扩展。";Place();
  }
  void OnReply(MoreData response){
    if(IsDisposed||!IsHandleCreated)return;
    if(response.body!=null)response.body=response.body.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\r\n");
    BeginInvoke((Action)(()=>{
      if(IsDisposed||response.seq!=seq||stamp!=source.Serial)return;
      if(response.logs!=null){
        clear=true;records.BeginUpdate();try{records.Items.Clear();records.Items.AddRange(response.logs);}finally{records.EndUpdate();clear=false;}
        if(records.Items.Count>0)records.SelectedIndex=0;
        else output.Text="本次对话尚无工具记录。";return;
      }
      reveal.Visible=response.masked;reveal.Text=raw?"重新遮住":"仅本条显示原文";
      info.Text=response.clipped?"原记录已截断，以下是保存下来的全部文字。":raw?"正在显示原文，请留意凭据。":mode.SelectedIndex==0?"自动遮挡可能遗漏敏感字段，复制前请检查。":"仅本机读取 · 当前对话";
      output.Text=response.body??"";output.SelectionStart=0;output.ScrollToCaret();Place();
    }));
  }
 }
}
