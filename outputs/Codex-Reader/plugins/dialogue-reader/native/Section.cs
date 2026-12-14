using System;
using System.Collections.Generic;
using System.Linq;
namespace SideRead {
 // Store chapter offsets relative to the scrollable document, not the monitor.
 internal sealed class Sections {
  readonly Dictionary<int,double> starts=new Dictionary<int,double>();
  string articleKey="";int index=-1,width;double height;IntPtr hwnd;
  internal int Active{get{return index;}}
  internal void Select(int value){index=value;}
  internal void Reflow(double boundary,double change,double newHeight) {
    foreach(int i in starts.Keys.ToArray())if(starts[i]>boundary)starts[i]+=change;
    height=newHeight;
  }
  internal void Reset(){starts.Clear();articleKey="";index=-1;}
  internal int Apply(Outline layout,bool fresh,int click){
    if(layout==null||!layout.Valid||layout.Heads.Count==0){Reset();return -1;}
    var s=layout.Current;double d=s.Scroll.Distance();
    string key=layout.Active+"|"+layout.Heads.Count+"|"+layout.Heads[0].Key+"|"+layout.Heads.Last().Key;
    if(s.Handle!=hwnd||articleKey!=key){
      Reset();hwnd=s.Handle;articleKey=key;width=s.EditWidth;height=d;
    }
    if(Math.Abs(width-s.EditWidth)>s.Dpi*8||Math.Abs(d-height)>Math.Max(100*s.Dpi,height*.08)){
      starts.Clear();width=s.EditWidth;height=d;
    }
    double origin=s.Scroll.Node==null?s.Frame.T+82*s.Dpi:s.Scroll.Box.Top;
    double current=d<=0?0:s.Scroll.Percent*d/100;
    double line=current+65*s.Dpi;
    int semantic=-1;double prev=Double.NegativeInfinity;
    for(int j=0;j<layout.Heads.Count;j++){
      Target row=layout.Heads[j];if(row.Selected)semantic=j;
      if(!fresh&&starts.ContainsKey(j)&&d>0)continue;
      var hit=row.Hit;
      if(hit==null||hit.Box.IsEmpty||hit.Box.Width<1||hit.Box.Height<1)continue;
      double y=hit.Box.Top-origin+current;
      if(Double.IsNaN(y)||Double.IsInfinity(y)||y<=prev+2*s.Dpi)continue;
      if(d>0&&(y< -6*s.Dpi||y>d+s.Scroll.Box.Height+10*s.Dpi))continue;
      starts[j]=y;prev=y;
    }
    if(click>=0&&click<layout.Heads.Count)index=click;
    else{
      int best=-1;double at=Double.NegativeInfinity;
      foreach(var pair in starts){
        int j=pair.Key;
        double boundary=line;
        if(index>=0&&j>index)boundary-=5*s.Dpi;
        if(index>=0&&j==index)boundary+=5*s.Dpi;
        if(pair.Value<=boundary&&pair.Value>at){at=pair.Value;best=j;}
      }
      if(best>=0){
        index=best;
        if(semantic>best&&!starts.ContainsKey(semantic))index=semantic;
      }else if(semantic>=0)index=semantic;
      else if(starts.ContainsKey(0)&&line<starts[0])index=0;
    }
    if(index<0||index>=layout.Heads.Count)index=0;
    for(int j=0;j<layout.Heads.Count;j++)layout.Heads[j].Selected=j==index;
    return index;
  }
 }
}
