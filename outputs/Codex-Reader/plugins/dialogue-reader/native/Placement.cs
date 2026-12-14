using System;
using System.IO;
using System.Threading;
using System.Drawing;
using System.Text;
using System.Globalization;
namespace SideRead {
 // Persist a horizontal proportion and vertical distance in logical pixels.
 // The top edge stays put when the number of headings changes.
 internal sealed class Placement : IDisposable {
  public bool Custom{get;private set;}
  public bool Armed{get;private set;}
  public bool Moving{get;private set;}
  Point press,origin;
  double xRatio,yOffset;
  // One delayed writer for both dragging and reset. Only the latest choice
  // matters; no filesystem or lock wait on a menu click.
  sealed class Request {
    public bool custom;public double x,y;
    public string Text(){return custom?x.ToString("R",CultureInfo.InvariantCulture)+"|"+y.ToString("R",CultureInfo.InvariantCulture):"auto";}
  }
  readonly object disk=new object();Request pending;readonly Timer writer;
  readonly string path;int failed;
  public bool TakeFailure(){return Interlocked.Exchange(ref failed,0)!=0;}
  public Placement():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DialogueReader","placement-v1.txt")){}
  internal Placement(string settings){
    path=settings;
    if(!String.IsNullOrEmpty(path))writer=new Timer(x=>Flush(),null,Timeout.Infinite,Timeout.Infinite);
    try{
      if(String.IsNullOrEmpty(path)||!File.Exists(path)||new FileInfo(path).Length>100)return;
      var v=File.ReadAllText(path).Split('|');double x,y;
      if(v.Length==2&&Double.TryParse(v[0],NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Double.TryParse(v[1],NumberStyles.Float,CultureInfo.InvariantCulture,out y)
       &&x>=0&&x<=1&&y>=0&&y<=32768){xRatio=x;yOffset=y;Custom=true;}
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  bool Save(){
    if(writer==null)return true;
    Interlocked.Exchange(ref pending,new Request{custom=Custom,x=xRatio,y=yOffset});
    return writer.Change(125,Timeout.Infinite);
  }
  internal void Flush(){
   lock(disk){
    var req=Interlocked.Exchange(ref pending,null);
    if(req==null)return;
    try{
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      File.WriteAllText(path,req.Text(),new UTF8Encoding(false));
      Interlocked.Exchange(ref failed,0);
    }catch(IOException){Interlocked.Exchange(ref failed,1);}
     catch(UnauthorizedAccessException){Interlocked.Exchange(ref failed,1);}
   }
  }
  public void Dispose(){if(writer!=null)writer.Dispose();Flush();}
  public bool Reset(){Cancel();if(!Custom)return true;Custom=false;return Save();}
  public void Cancel(){Armed=false;Moving=false;}
  public static int Clamp(int v,int lo,int hi){return Math.Max(lo,Math.Min(v,hi));}
  public static Rectangle Area(Outline o,Rectangle desktop){
    var s=o.Current;int pad=(int)Math.Ceiling(7*s.Dpi);
    int left=Math.Max(s.Frame.L,s.MainX)+pad;
    if(!s.Scroll.Box.IsEmpty&&s.Scroll.Box.Width>0)left=Math.Max(left,(int)Math.Ceiling(s.Scroll.Box.Left)+pad);
    if(o.Rail.Visible)left=Math.Max(left,o.Rail.Bounds.Right+pad);
    if(!s.MarkerBounds.IsEmpty)left=Math.Max(left,(int)Math.Ceiling(s.MarkerBounds.Right)+pad);
    int top=s.Frame.T+(int)Math.Round(55*s.Dpi),right=s.Frame.Rt-pad,bottom=s.Frame.B-pad;
    if(!s.Scroll.Box.IsEmpty&&s.Scroll.Box.Width>0){
      top=Math.Max(top,(int)Math.Ceiling(s.Scroll.Box.Top)+pad);
      right=Math.Min(right,(int)Math.Floor(s.Scroll.Box.Right)-pad);
      bottom=Math.Min(bottom,(int)Math.Floor(s.Scroll.Box.Bottom)-pad);
    }
    if(s.EditY>top+130*s.Dpi&&s.EditY<=bottom)bottom=Math.Min(bottom,s.EditY-(int)Math.Ceiling(18*s.Dpi));
    var result=Rectangle.Intersect(desktop,Rectangle.FromLTRB(left,top,right,bottom));
    return result.Width>0&&result.Height>0?result:Rectangle.Empty;
  }
  public static Point FitPoint(Rectangle area,Size size,Point p){
    return new Point(Clamp(p.X,area.Left,area.Right-size.Width),Clamp(p.Y,area.Top,area.Bottom-size.Height));
  }
  public Point Resolve(Rectangle area,Size size,float dpi,Point automatic){
    if(!Custom)return FitPoint(area,size,automatic);
    int x=area.Left+(int)Math.Round(Math.Max(0,area.Width-size.Width)*xRatio);
    int y=area.Top+(int)Math.Round(yOffset*dpi);
    return FitPoint(area,size,new Point(x,y));
  }
  public void Press(Point screen,Point at){Armed=true;Moving=false;press=screen;origin=at;}
  public Point Move(Point cursor,Rectangle area,Size size,float dpi){
    if(!Armed)return origin;
    int dx=cursor.X-press.X,dy=cursor.Y-press.Y;
    if(!Moving&&Math.Abs(dx)<4*dpi&&Math.Abs(dy)<4*dpi)return origin;
    Moving=true;
    return FitPoint(area,size,new Point(origin.X+dx,origin.Y+dy));
  }
  public bool Drop(Rectangle area,Rectangle bounds,float dpi){
    bool commit=Armed&&Moving;Cancel();
    if(!commit||area.IsEmpty||dpi<=0)return true;
    Point pt=FitPoint(area,bounds.Size,bounds.Location);
    xRatio=(pt.X-area.Left)/(double)Math.Max(1,area.Width-bounds.Width);
    yOffset=(pt.Y-area.Top)/(double)dpi;Custom=true;
    return Save();
  }
 }
}
