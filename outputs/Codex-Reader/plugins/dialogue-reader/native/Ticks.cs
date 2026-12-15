using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

namespace SideRead {
 // A nonactivating question preview. It never sends input to the underlying app.
 internal class QuestionCard:Form {
   string question;Font font;int offset,total,margin;bool dark;
   protected override bool ShowWithoutActivation{get{return true;}}
   protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x00000080|0x20;return c;}}
   public QuestionCard(){
     FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;AccessibleName="问题预览";
   }
   public void Preview(Target item,Point at,Outline outline,bool night,int ordinal,int totalCount){
     var area=Screen.FromPoint(at).WorkingArea;
     var host=outline.Current;
     if(host!=null)area=Rectangle.Intersect(area,Rectangle.FromLTRB(ChatViewport.Left(host),host.Frame.T,ChatViewport.Right(host),host.Frame.B));
     if(area.Height<100*outline.Zoom){Hide();return;}
     int width=Math.Min((int)(outline.Zoom*444),area.Right-at.X-16);
     if(width<140){Hide();return;}
     dark=night;question="第 "+ordinal+" 问   /   "+totalCount+"\r\n\r\n"+item.Name;offset=0;margin=(int)(outline.Zoom*14);
     int sizePx=Math.Max(12,(int)(14*outline.Zoom));
     if(font==null||font.Size!=sizePx){if(font!=null)font.Dispose();font=new Font("Microsoft YaHei UI",sizePx,FontStyle.Regular,GraphicsUnit.Pixel);}
     var size=TextRenderer.MeasureText(question,font,new Size(width-margin*2,Int32.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
     total=size.Height+margin*2;if(total>area.Height*.65){question="Shift + 滚轮可查看长问题\r\n"+question;total+=font.Height+margin/2;}
     int height=Math.Min((int)(area.Height*.65),Math.Max((int)(53*outline.Zoom),total));
     Bounds=new Rectangle(at.X,Math.Max(area.Top+15,Math.Min(area.Bottom-height-20,at.Y-height/2)),Math.Min(width,Math.Max((int)(160*outline.Zoom),size.Width+margin*2+8)),height);
     if(!Visible)Show();Invalidate();
   }
   public void Roll(int delta){offset=Math.Max(0,Math.Min(total-Height,offset-delta*margin*3));Invalidate();}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.Clear(dark?Color.FromArgb(37,40,41):Color.White);
    using(var p=new Pen(dark?Color.FromArgb(85,88,89):Color.FromArgb(218,223,223),Math.Max(1,margin/13)))g.DrawRectangle(p,1,1,Width-3,Height-3);
    if(font==null)return;
    var f=dark?Color.White:Color.FromArgb(32,35,36);
    g.SetClip(new Rectangle(1,margin,Width-2,Height-2*margin));
    TextRenderer.DrawText(g,question,font,new Rectangle(margin,margin-offset,Width-margin*2,Math.Max(Height,total)),f,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.PreserveGraphicsClipping);
    if(total>Height){using(var brush=new SolidBrush(Color.FromArgb(115,149,142)))g.FillRectangle(brush,Width-7,margin+(Height-2*margin)*offset/total,3,Math.Max(6,(Height-2*margin)*Height/total));}
   }
   protected override void Dispose(bool disposing){if(disposing&&font!=null)font.Dispose();base.Dispose(disposing);}
 }
 internal class Ticks:Form{
   Outline data;List<Target> qs=new List<Target>();int over=-2,selected=-1,first,down=-2;bool dark;Point press;
   int pressedId=-1;string pressedKey=null;
   readonly QuestionCard popup=new QuestionCard();
   readonly ReaderMenu context=new ReaderMenu(192);
   public bool MenuVisible{get{return context.Visible;}}
   public void EndMenu(){if(context.Visible)context.Close(ToolStripDropDownCloseReason.ItemClicked);}
   public void ClearChat(){
     EndMenu();popup.Hide();Hide();data=null;contextItem=null;qs=new List<Target>();
     first=0;selected=-1;over=down=-2;pressedKey=null;
   }
   public void SetTheme(bool night){dark=night;popup.Hide();over=-2;Invalidate();}
   Target contextItem;
   public Action<Target> UserJump;
   public Action OpenRecords;
   public bool IsPressing{get{return down>=0;}}
   protected override bool ShowWithoutActivation{get{return true;}}
   protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x00000080;return c;}}
   protected override void WndProc(ref Message m){if(m.Msg==0x0021){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
   public Ticks(){
    Text="对话阅读 · 问答";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;Cursor=Cursors.Hand;
    context.Add("复制问题原文",Symbol.Copy,(o,e)=>{if(contextItem!=null)try{Clipboard.SetDataObject(contextItem.Name,true,1,10);}catch{}});
    context.Add("定位到当前问题",Symbol.Locate,(o,e)=>{if(data!=null){first=data.Rail.Follow(first,selected);over=-2;Invalidate();}});
    context.Split();
    context.Add("扩展记录",Symbol.Details,(o,e)=>{var open=OpenRecords;if(open!=null)open();});
    context.Prepare(1,false);
    MouseLeave+=(s,e)=>{over=-2;down=-2;popup.Hide();Invalidate();};
    VisibleChanged+=(s,e)=>{if(!Visible){popup.Hide();down=over=-2;contextItem=null;}};
   }
   int D(double n){return (int)Math.Round(n*data.Zoom);}
   public void Render(Outline current,bool night,bool hide){
     bool same=data!=null&&current!=null&&Object.ReferenceEquals(data.Data,current.Data);
     bool newTheme=dark!=night;
     data=current;dark=night;
     if(current==null||!current.OfferList||hide||!current.Valid){Hide();popup.Hide();return;}
     var list=current.Questions;
     var rail=current.Rail;
     bool newList=!same||list.Count!=qs.Count||Bounds!=rail.Bounds;
     if(newList){popup.Hide();down=over=-2;}
     qs=list;
     if(Bounds!=rail.Bounds)Bounds=rail.Bounds;
     int currentIndex=current.CurrentQuestion;
     // Hiding for a preview or annotation must not reset a manually browsed range.
     if(!same||selected<0||(selected!=currentIndex&&(!Visible||!Bounds.Contains(Cursor.Position))))first=rail.Follow(first,currentIndex);
     first=rail.Limit(first);bool paint=newList||newTheme||!Visible||currentIndex!=selected;selected=currentIndex;
     if(!Visible)Show();if(paint)Invalidate();
   }
   void Hover(int n){
     if(n==over)return;
     over=n;
     if(n>=0&&n<qs.Count){
       int y=data.Rail.RowY(n-first);
       if(n<first||n>=first+data.Rail.Capacity)y=data.Rail.Offset+data.Rail.Header/2;
       popup.Preview(qs[n],PointToScreen(new Point(Width+D(3),y)),data,dark,n+1,qs.Count);
     }else popup.Hide();
     Invalidate();
   }
   protected override void OnMouseWheel(MouseEventArgs e){
     if(data==null||e.Delta==0)return;
     down=-2;
     if(qs.Count<=data.Rail.Capacity||Control.ModifierKeys.HasFlag(Keys.Shift)){
       if(popup.Visible)popup.Roll(Math.Sign(e.Delta));return;
     }
     int by=Math.Sign(e.Delta)*Math.Max(1,Math.Abs(e.Delta)/120)*3;
     int updated=data.Rail.Limit(first-by);
     if(updated==first)return;
     first=updated;over=-2;Hover(At(e.Y));Invalidate();
   }
   int At(int y){return data==null?-1:data.Rail.IndexAt(y,first,selected);}
   protected override void OnMouseMove(MouseEventArgs e){if(data!=null)Hover(At(e.Y));}
   protected override void OnMouseDown(MouseEventArgs e){
     int i=At(e.Y);down=e.Button==MouseButtons.Left?i:-2;
     if(down>=0&&down<qs.Count){press=PointToScreen(e.Location);pressedKey=qs[down].Key;pressedId=qs[down].Index;}
   }
   protected override void OnMouseUp(MouseEventArgs e){
     int n=At(e.Y);bool valid=down==n;down=-2;
     if(n<0||n>=qs.Count)return;
     if(e.Button==MouseButtons.Right){contextItem=qs[n];popup.Hide();context.Prepare(data.Zoom,dark);context.Show(this,e.Location);return;}
     var pt=PointToScreen(e.Location);
     if(!valid||e.Button!=MouseButtons.Left||pressedId!=qs[n].Index||pressedKey!=qs[n].Key||Math.Abs(press.Y-pt.Y)>D(5)||Math.Abs(press.X-pt.X)>D(9))return;
     popup.Hide();over=-2;selected=n;Invalidate();Update();
     if(UserJump!=null)UserJump(qs[n]);
   }
   protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(dark?Color.FromArgb(32,33,35):Color.White);}
   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);if(data==null||!data.OfferList)return;var g=e.Graphics;
    var rail=data.Rail;
    Color dim=dark?Color.FromArgb(144,151,152):Color.FromArgb(174,182,181),strong=dark?Color.White:Color.FromArgb(45,50,51),green=dark?Color.FromArgb(126,217,188):Color.FromArgb(14,114,89);
    using(Font head=new Font("Microsoft YaHei UI",D(11.5),FontStyle.Regular,GraphicsUnit.Pixel)){
     TextRenderer.DrawText(g,"问答",head,new Rectangle(0,rail.Offset,Width,rail.Header),dark?Color.LightGray:Color.DimGray,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
    }
    using(var normal=new SolidBrush(dim))using(var hot=new SolidBrush(green))using(var bold=new SolidBrush(strong)){
     for(int i=0;i<rail.Capacity&&i+first<qs.Count;i++){
       int n=first+i,dist=Math.Abs(n-selected);
       int y=rail.RowY(i);
       int w=n==over?29:n==selected?25:dist==1?18:dist==2?13:9;
       int length=Math.Min(D(w),Width-D(10));
       g.FillRectangle(n==over?hot:n==selected?bold:normal,(Width-length)/2,y-D(1),length,Math.Max(2,D(1.6)));
     }
     if(qs.Count>rail.Capacity){
       int span=rail.Capacity*rail.Pitch;
       int h=Math.Max(D(7),span*rail.Capacity/qs.Count);
       g.FillRectangle(normal,Width-D(3),rail.Offset+rail.Header+(span-h)*first/(qs.Count-rail.Capacity),Math.Max(1,D(1.3)),h);
       if(rail.Footer>=D(15)){
        string range=(first+1)+"–"+(first+rail.Capacity);
        using(var info=new Font("Segoe UI",D(range.Length>=7?9:10),FontStyle.Regular,GraphicsUnit.Pixel)){
         TextRenderer.DrawText(g,range,info,new Rectangle(0,rail.Offset+rail.Header+span,Width,rail.Footer),dark?Color.Silver:Color.DimGray,
           TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
        }
       }
     }
    }
   }
   protected override void Dispose(bool disposing){if(disposing){popup.Dispose();context.Dispose();}base.Dispose(disposing);}
 }
}
