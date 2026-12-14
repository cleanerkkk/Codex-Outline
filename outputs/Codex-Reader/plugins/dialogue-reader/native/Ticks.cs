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
   public void Preview(Target item,Point at,Outline outline,bool night){
     var area=Screen.FromPoint(at).WorkingArea;
     int width=Math.Min((int)(outline.Zoom*444),area.Right-at.X-16);
     if(width<140){Hide();return;}
     dark=night;question=item.Name;offset=0;margin=(int)(outline.Zoom*14);
     if(font!=null)font.Dispose();font=new Font("Microsoft YaHei UI",Math.Max(12,(int)(14*outline.Zoom)),FontStyle.Regular,GraphicsUnit.Pixel);
     var size=TextRenderer.MeasureText(question,font,new Size(width-margin*2,Int32.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
     total=size.Height+margin*2;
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
   Outline data;List<Target> qs=new List<Target>();int over=-2,selected=-1,step,down=-2;bool dark;
   readonly QuestionCard popup=new QuestionCard();
   public Action<Target> UserJump;
   protected override bool ShowWithoutActivation{get{return true;}}
   protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x00000080;return c;}}
   protected override void WndProc(ref Message m){if(m.Msg==0x0021){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
   public Ticks(){
    Text="对话阅读 · 问答";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;Cursor=Cursors.Hand;
    MouseLeave+=(s,e)=>{over=-2;down=-2;popup.Hide();Invalidate();};
    VisibleChanged+=(s,e)=>{if(!Visible){popup.Hide();down=over=-2;}};
   }
   int D(double n){return (int)Math.Round(n*data.Zoom);}
   public void Render(Outline current,bool night,bool hide){
     data=current;dark=night;
     if(current==null||!current.OfferList||hide||!current.Valid){Hide();popup.Hide();return;}
     var list=current.Questions;
     if(list.Count!=qs.Count||list.Where((t,i)=>t.Key!=qs[i].Key).Any()){popup.Hide();down=over=-2;}
     qs=list;step=D(15);
     Bounds=new Rectangle(data.X-D(45),data.Y,D(42),qs.Count*step+D(41));
     selected=current.CurrentQuestion;
     if(!Visible)Show();Invalidate();
   }
   protected override void OnMouseWheel(MouseEventArgs e){if(popup.Visible)popup.Roll(Math.Sign(e.Delta));}
   int At(int y){if(y<D(35))return selected;return Math.Min(qs.Count-1,(y-D(35))/step);}
   protected override void OnMouseMove(MouseEventArgs e){
     if(data==null)return;int n=At(e.Y);
     if(n==over)return;over=n;
     if(n>=0&&n<qs.Count)popup.Preview(qs[n],PointToScreen(new Point(Width+D(3),D(35)+n*step+step/2)),data,dark);
     Invalidate();
   }
   protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left?At(e.Y):-2;}
   protected override void OnMouseUp(MouseEventArgs e){
     if(data==null)return;int n=At(e.Y);bool valid=down==n;down=-2;
     if(valid&&n>=0&&n<qs.Count&&e.Button==MouseButtons.Left&&UserJump!=null){popup.Hide();UserJump(qs[n]);}
   }
   protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(dark?Color.FromArgb(32,33,35):Color.White);}
   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);if(data==null)return;var g=e.Graphics;
    Color dim=dark?Color.FromArgb(144,151,152):Color.FromArgb(185,191,191),strong=dark?Color.White:Color.FromArgb(45,50,51),green=dark?Color.FromArgb(126,217,188):Color.FromArgb(14,114,89);
    using(Font head=new Font("Microsoft YaHei UI",D(12),FontStyle.Regular,GraphicsUnit.Pixel)){
     TextRenderer.DrawText(g,"问答",head,new Rectangle(0,0,Width,D(40)),dark?Color.LightGray:Color.DimGray,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
    }
    using(var normal=new SolidBrush(dim))using(var hot=new SolidBrush(green))using(var bold=new SolidBrush(strong)){
     for(int i=0;i<qs.Count;i++){
       int y=D(35)+i*step+step/2;
       int w=i==over?28:i==selected?24:14;
       g.FillRectangle(i==over?hot:i==selected?bold:normal,D(9),y-D(1),D(w),Math.Max(2,D(1.65)));
     }
    }
   }
   protected override void Dispose(bool disposing){if(disposing)popup.Dispose();base.Dispose(disposing);}
 }
}
