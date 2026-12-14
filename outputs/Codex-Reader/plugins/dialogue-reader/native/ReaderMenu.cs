using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Collections.Generic;

namespace SideRead {
 internal enum Symbol { Copy,Locate,Reset,Refresh,Details,Lines,Comment,Moon,Pause,Play,Exit }
 internal sealed class ReaderItem:ToolStripMenuItem {
   public Symbol Glyph;
   public bool Toggle;
   public ReaderItem(string name,Symbol symbol,EventHandler fn,bool toggle):base(name) {
    Glyph=symbol;Toggle=toggle;CheckOnClick=toggle;AutoSize=false;
    Padding=Padding.Empty;Margin=Padding.Empty;AutoToolTip=false;
    AccessibleName=name;
    if(fn!=null)Click+=fn;
   }
   protected override void OnPaint(PaintEventArgs e) {
    var m=Owner as ReaderMenu;
    if(m==null){base.OnPaint(e);return;}
    m.DrawCommand(e.Graphics,ClientArea(),this,Selected||Pressed);
   }
   Rectangle ClientArea(){return new Rectangle(Point.Empty,Size);}
 }
 internal sealed class MenuLine:ToolStripSeparator {
   public MenuLine(){AutoSize=false;Margin=Padding.Empty;Padding=Padding.Empty;}
   protected override void OnPaint(PaintEventArgs e){
     var m=Owner as ReaderMenu;if(m!=null)m.DrawLine(e.Graphics,new Rectangle(Point.Empty,Size));
   }
 }
 internal sealed class PlainMenuRenderer:ToolStripRenderer {}
 internal sealed partial class ReaderMenu:ContextMenuStrip {
   protected override Padding DefaultPadding{get{return new Padding(0,outer,0,outer);}}
   float z=1;bool night;bool laidOut;
   Font face;
   Color surface,ink,subtle,divider,accent,accentFill,toggleOff,outline,warn,warnFill;
   int outer,row,line,commandWidth;
   readonly int logicalWidth;
   public bool Night{get{return night;}}
   public ReaderMenu(int dipWidth=224){
     logicalWidth=dipWidth;AutoClose=true;
     Renderer=new PlainMenuRenderer();ShowImageMargin=false;ShowCheckMargin=false;
     ShowItemToolTips=false;DropShadowEnabled=true;TabStop=false;AutoSize=false;DoubleBuffered=true;
     AccessibleName="对话阅读菜单";
     Prepare(1,false);
   }
   int D(double v){return Math.Max(1,(int)Math.Round(v*z));}
   public ReaderItem Add(string title,Symbol icon,EventHandler fn=null,bool toggle=false){
     var b=new ReaderItem(title,icon,fn,toggle);Items.Add(b);laidOut=false;return b;
   }
   public void Split(){Items.Add(new MenuLine());laidOut=false;}
   public void Prepare(float zoom,bool dark){
     if(zoom<=0)zoom=1;zoom=Math.Min(4,zoom);
     if(laidOut&&Math.Abs(z-zoom)<.01f&&night==dark)return;
     SuspendLayout();
     z=zoom;night=dark;
     surface=Col(0xffffff,0x232726);ink=Col(0x222a28,0xeff4f1);subtle=Col(0x5d706a,0xb2c2ba);
     divider=Col(0xe7ebe9,0x393f3c);accent=Col(0x09705b,0x84daba);accentFill=Col(0xe7f4ef,0x26473c);
     toggleOff=Col(0xcad2ce,0x555f5a);outline=Col(0xdce3df,0x454e49);warn=Col(0xb63d3e,0xff9c9b);warnFill=Col(0xffefed,0x4b3032);
     BackColor=surface;ForeColor=ink;
     outer=D(6);row=D(35);line=D(11);commandWidth=D(logicalWidth);
     Padding=DefaultPadding;
     var old=face;face=new Font("Microsoft YaHei UI",13.1f*z,FontStyle.Regular,GraphicsUnit.Pixel);
     Font=face;
     foreach(ToolStripItem x in Items){
       x.Font=face;x.Size=new Size(commandWidth,x is ReaderItem?row:line);
     }
     laidOut=true;
     ResumeLayout(false);SizeToItems();if(old!=null)old.Dispose();
   }
   Color Col(int a,int b){return Color.FromArgb((night?b:a)|unchecked((int)0xff000000));}
   public void SizeToItems(){
     if(Padding!=DefaultPadding)Padding=DefaultPadding;
     int h=outer*2;
     foreach(ToolStripItem x in Items)if(x.Available)h+=x is ReaderItem?row:line;
     var sz=new Size(commandWidth,Math.Max(h,1));
     if(Size!=sz||Region==null){
       Size=sz;
       using(var p=Round(new RectangleF(0,0,sz.Width,sz.Height),D(12))){
        Region=new Region(p);
       }
     }
     PerformLayout();
   }
   protected override void OnOpening(CancelEventArgs args){
     base.OnOpening(args);
     if(!args.Cancel)SizeToItems();
   }
   protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(surface);}
   protected override void OnPaint(PaintEventArgs e){
     base.OnPaint(e);
     Border(e.Graphics,new Rectangle(Point.Empty,Size));
   }
   internal static GraphicsPath Round(RectangleF box,float radius){
     float r=Math.Min(Math.Min(box.Width,box.Height),radius*2f);
     var gp=new GraphicsPath();
     if(r<1){gp.AddRectangle(box);return gp;}
     gp.AddArc(box.Left,box.Top,r,r,180,90);
     gp.AddArc(box.Right-r,box.Top,r,r,270,90);
     gp.AddArc(box.Right-r,box.Bottom-r,r,r,0,90);
     gp.AddArc(box.Left,box.Bottom-r,r,r,90,90);
     gp.CloseFigure();return gp;
   }
   static void Pill(Graphics g,Color color,RectangleF box,float radius){
     using(var b=new SolidBrush(color))using(var p=Round(box,radius))g.FillPath(b,p);
   }
   void Border(Graphics g,Rectangle r){
     var mode=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
     float w=Math.Max(1,z*.75f);
     using(var p=Round(new RectangleF(w/2,w/2,r.Width-w,r.Height-w),D(12)))
     using(var pen=new Pen(outline,w))g.DrawPath(pen,p);
     g.SmoothingMode=mode;
   }
   internal void DrawLine(Graphics g,Rectangle b){
     using(var fill=new SolidBrush(surface))g.FillRectangle(fill,b);
     using(var p=new Pen(divider,D(.65)))g.DrawLine(p,b.Left+D(15),b.Top+b.Height/2,b.Right-D(15),b.Top+b.Height/2);
   }
   internal void DrawCommand(Graphics g,Rectangle b,ReaderItem cmd,bool hover){
     b.Inflate(-outer,0);
     bool danger=cmd.Glyph==Symbol.Exit,on=cmd.Toggle&&cmd.Checked;
     var saved=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
     using(var bg=new SolidBrush(surface))g.FillRectangle(bg,b);
     if(hover&&cmd.Enabled)Pill(g,danger?warnFill:accentFill,new RectangleF(b.X,b.Y+D(1),b.Width,b.Height-2*D(1)),D(7));
     var c=!cmd.Enabled?subtle:danger?warn:hover?accent:ink;
     var icon=danger?warn:hover||on?accent:subtle;
     var y=b.Y+b.Height/2;
     DrawIcon(g,cmd.Glyph,icon,b.X+D(11),y-D(9),D(18));
     if(cmd.Toggle){
       float h=16*z,w=29*z,knob=12*z;
       float x=b.Right-D(11)-w;
       Pill(g,on?Col(0x11775f,0x51b491):toggleOff,new RectangleF(x,y-h/2,w,h),h/2);
       using(var fill=new SolidBrush(Color.White))g.FillEllipse(fill,on?x+w-knob-2*z:x+2*z,y-knob/2,knob,knob);
     }
     g.Restore(saved);
     var previousHint=g.TextRenderingHint;
     g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
     using(var format=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
     using(var brush=new SolidBrush(c))g.DrawString(cmd.Text,face,brush,new RectangleF(b.X+D(40),b.Y,b.Width-D(cmd.Toggle?86:49),b.Height),format);
     g.TextRenderingHint=previousHint;
   }
   internal static void DrawIcon(Graphics g,Symbol s,Color color,float x,float y,float size){
     var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/24f,size/24f);
     using(var p=new Pen(color,1.7f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
       switch(s){
        case Symbol.Copy:
         using(var path=Round(new RectangleF(8,8,13,13),2.6f))g.DrawPath(p,path);
         g.DrawLines(p,new[]{new Point(5,16),new Point(3,16),new Point(3,4),new Point(4,3),new Point(16,3),new Point(16,5)});break;
        case Symbol.Locate:
         g.DrawEllipse(p,4,4,16,16);g.DrawEllipse(p,9,9,6,6);g.DrawLine(p,12,1,12,5);g.DrawLine(p,12,19,12,23);g.DrawLine(p,1,12,5,12);g.DrawLine(p,19,12,23,12);break;
        case Symbol.Reset:
         g.DrawArc(p,4,4,16,16,172,292);g.DrawLines(p,new[]{new Point(3,6),new Point(3,13),new Point(10,13)});break;
        case Symbol.Refresh:
         g.DrawArc(p,4,4,16,16,190,133);g.DrawArc(p,4,4,16,16,10,133);
         g.DrawLines(p,new[]{new Point(19,3),new Point(19,8),new Point(14,8)});g.DrawLines(p,new[]{new Point(5,21),new Point(5,16),new Point(10,16)});break;
        case Symbol.Details:
         using(var path=Round(new RectangleF(4,3,16,18),3))g.DrawPath(p,path);
         g.DrawLine(p,8,8,16,8);g.DrawLine(p,8,12,16,12);g.DrawLine(p,8,16,12,16);break;
        case Symbol.Lines:
         g.DrawLine(p,4,5,13,5);g.DrawLine(p,4,10,20,10);g.DrawLine(p,4,15,15,15);g.DrawLine(p,4,20,9,20);break;
        case Symbol.Comment:
         g.DrawLines(p,new[]{new Point(6,18),new Point(3,18),new Point(3,5),new Point(4,4),new Point(20,4),new Point(21,5),new Point(21,17),new Point(20,18),new Point(12,18),new Point(7,22),new Point(7,18)});g.DrawLine(p,7,9,17,9);g.DrawLine(p,7,13,13,13);break;
        case Symbol.Moon:
         using(var moon=new GraphicsPath()){
           moon.AddBezier(11,3,6,4,1,10,5,17);moon.AddBezier(5,17,9,24,19,21,21,14);moon.AddBezier(21,14,14,17,8,10,11,3);g.DrawPath(p,moon);
         }break;
        case Symbol.Pause:
         g.DrawLine(p,8,5,8,19);g.DrawLine(p,16,5,16,19);break;
        case Symbol.Play:
         g.DrawPolygon(p,new[]{new Point(7,4),new Point(19,12),new Point(7,20)});break;
        case Symbol.Exit:
         g.DrawArc(p,4,4,16,16,304,292);g.DrawLine(p,12,2,12,11);break;
       }
     }
     g.Restore(st);
   }
   protected override void Dispose(bool disposing){
     if(disposing){StopWatching();if(popTimer!=null){popTimer.Dispose();popTimer=null;}}
     base.Dispose(disposing);
     if(disposing&&face!=null){face.Dispose();face=null;}
   }
 }
}
