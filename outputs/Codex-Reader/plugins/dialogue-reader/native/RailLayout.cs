using System;
using System.Drawing;
using System.Linq;
using Rect=System.Windows.Rect;

namespace SideRead {
 // All coordinates are screen pixels. One continuous hit surface sits over the
 // marker column, including the transparent gaps between host buttons.
 internal sealed class RailLayout {
  public Rectangle Bounds;
  public int Offset,Header,Pitch,Capacity,Count,Footer;
  public const int LimitPerView=15;
  public int RowY(int i){return Offset+Header+i*Pitch+Pitch/2;}
  public int BlockHeight{get{return Header+Pitch*Capacity+Footer;}}
  public bool CoversHost,Visible;
  public static RailLayout Calculate(Scan s,int questions){
    RailLayout layout=new RailLayout{Count=questions};
    if(questions<1||s.Dpi<=0||s.BodyX<=s.MainX)return layout;
    Func<double,int> px=(v)=>(int)Math.Ceiling(v*s.Dpi);
    int scrollLeft=s.Scroll.Box.IsEmpty||s.Scroll.Box.Width<1?s.MainX:(int)Math.Floor(s.Scroll.Box.Left);
    int edge=Math.Max(s.MainX,Math.Max(s.Frame.L,scrollLeft));
    int top=Math.Max(s.Frame.T+px(47),s.Scroll.Box.IsEmpty||s.Scroll.Box.Height<=0?s.Frame.T+px(63):(int)Math.Floor(s.Scroll.Box.Top));
    int bottom=s.Frame.B-px(15);
    if(!s.Scroll.Box.IsEmpty&&s.Scroll.Box.Height>0)bottom=Math.Min(bottom,(int)Math.Ceiling(s.Scroll.Box.Bottom));
    int bodyBound=s.BodyX-px(10);
    Rect old=s.MarkerBounds;
    bool measured=!old.IsEmpty&&old.Height>0&&old.Width>0&&old.Width<=px(74)&&
       old.Left>=edge-px(3)&&old.Right<=bodyBound&&old.Bottom>top&&old.Top<bottom;
    // Empty space is measured on the conversation side of the history panel.
    // Never hide history controls or text just to fill a wide hitbox.
    int x=measured?Math.Max(edge,(int)Math.Floor(old.Left)-px(5)):Math.Max(edge,s.SideEnd)+px(9);
    int right=measured?Math.Max(x+px(46),(int)Math.Ceiling(old.Right)+px(5)):x+px(46);
    right=Math.Min(right,bodyBound);
    if(right-x<px(32)||bottom-top<px(58))return layout;
    // Center the visible controls within the reading viewport. The backing
    // window may be taller to mask the entire host rail, even with 500 turns.
    int readingBottom=bottom;
    if(s.EditY>top+px(120)&&s.EditY<=bottom)readingBottom=Math.Max(top+px(100),s.EditY-px(15));
    int room=readingBottom-top;
    int head=px(30),pitch=px(15),tail=px(8);
    int budget=Math.Max(px(82),Math.Min(room,(int)(room*.57)));
    int capacity=Math.Max(1,Math.Min(LimitPerView,Math.Min(questions,(budget-head-tail)/pitch)));
    if(questions>capacity){
      tail=px(25);
      capacity=Math.Max(1,Math.Min(capacity,(budget-head-tail)/pitch));
      if(capacity%2==0&&capacity>1)capacity--;
    }
    if(head+capacity*pitch+tail>room)tail=Math.Max(0,room-head-capacity*pitch);
    int blockHeight=head+capacity*pitch+tail;
    int blockTop=top+(room-blockHeight)/2, y=blockTop, lower=blockTop+blockHeight;
    if(measured){
      y=Math.Min(y,Math.Max(top,(int)Math.Floor(old.Top)-px(3)));
      lower=Math.Max(lower,Math.Min(bottom,(int)Math.Ceiling(old.Bottom)+px(3)));
    }
    layout.Bounds=Rectangle.FromLTRB(x,y,right,lower);
    layout.Offset=blockTop-y;layout.Header=head;layout.Footer=tail;
    layout.Pitch=pitch;layout.Capacity=capacity;
    layout.Visible=true;
    layout.CoversHost=measured&&old.Left>=x&&old.Right<=right&&Math.Max(old.Top,top)>=y&&Math.Min(old.Bottom,bottom)<=lower;
    return layout;
  }
  public int Limit(int first){return Math.Max(0,Math.Min(Math.Max(0,Count-Capacity),first));}
  public int Follow(int first,int active){
    first=Limit(first);
    return Limit(active-Capacity/2);
  }
  public int IndexAt(int y,int first,int selected){
    if(!Visible||y<0||y>=Bounds.Height||Pitch<1)return -1;
    y-=Offset;
    if(y<0||y>=Header+Pitch*Capacity)return -1;
    if(y<Header)return selected;
    int row=(y-Header)/Pitch;
    return row<Capacity&&row+first<Count?row+first:-1;
  }
 }
}
