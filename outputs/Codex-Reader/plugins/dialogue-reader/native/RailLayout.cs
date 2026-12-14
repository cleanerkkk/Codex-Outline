using System;
using System.Drawing;
using System.Linq;
using Rect=System.Windows.Rect;

namespace SideRead {
 // All coordinates are screen pixels. One continuous hit surface sits over the
 // marker column, including the transparent gaps between host buttons.
 internal sealed class RailLayout {
  public Rectangle Bounds;
  public int Header,Pitch,Capacity,Count;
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
    int capHeight=bottom-top,head=px(34),tail=px(7);
    int available=Math.Min((int)(s.Frame.Height*.72),capHeight);
    if(measured)available=Math.Max(available,Math.Min(capHeight,(int)Math.Ceiling(old.Height)+head+tail));
    int pitch=Math.Max(px(11),Math.Min(px(16),(available-head-tail)/questions));
    int capacity=Math.Min(questions,Math.Max(1,(available-head-tail)/pitch));
    int h=head+pitch*capacity+tail;
    int desiredTop=s.Frame.T+(int)Math.Max(px(84),Math.Min(px(190),s.Frame.Height*.176));
    if(measured){
      int markerTop=Math.Max(top,(int)Math.Floor(old.Top)-px(3));
      int markerBottom=Math.Min(bottom,(int)Math.Ceiling(old.Bottom)+px(3));
      desiredTop=Math.Max(top,markerTop-head);
      h=Math.Max(h,markerBottom-desiredTop);
    }
    h=Math.Min(h,capHeight);
    int y=Math.Max(top,Math.Min(bottom-h,desiredTop));
    layout.Bounds=new Rectangle(x,y,right-x,h);
    layout.Header=head;layout.Pitch=pitch;layout.Capacity=capacity;
    layout.Visible=true;
    layout.CoversHost=measured&&old.Left>=x&&old.Right<=right&&Math.Max(old.Top,top)>=y&&Math.Min(old.Bottom,bottom)<=y+h;
    return layout;
  }
  public int Limit(int first){return Math.Max(0,Math.Min(Math.Max(0,Count-Capacity),first));}
  public int Follow(int first,int active){
    first=Limit(first);
    return active<first||active>=first+Capacity?Limit(active-Capacity/2):first;
  }
  public int IndexAt(int y,int first,int selected){
    if(!Visible||y<0||y>=Bounds.Height||Pitch<1)return -1;
    if(y<Header)return selected;
    int row=(y-Header)/Pitch;
    return row<Capacity&&row+first<Count?row+first:-1;
  }
 }
}
