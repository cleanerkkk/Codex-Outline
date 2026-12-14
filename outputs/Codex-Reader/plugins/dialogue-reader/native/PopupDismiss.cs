using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SideRead {
 // A menu is non-activating, so a click in the host may not change focus.
 // Listen only while the popup is open. Outside presses are observed, never
 // swallowed or replayed; no hook, transparent overlay or host window messages.
 internal sealed partial class ReaderMenu {
   const int WmInput=0x00ff, WmHotkey=0x0312, EscapeId=0x5481;
   const uint InputSink=0x100,Remove=1,ReadPacket=0x10000003;
   const ushort DownMask=0x155; // left, right, middle, X1 and X2 button DOWN
   [StructLayout(LayoutKind.Sequential)]
   struct MouseDevice { public ushort page,usage;public uint flags;public IntPtr target; }
   [StructLayout(LayoutKind.Sequential)]
   struct InputHeader { public uint kind,size;public IntPtr device,parameter; }
   [StructLayout(LayoutKind.Sequential)]
   struct MousePacket { public InputHeader header;public ushort flags,pad,buttons,wheel;public uint rawButtons;public int dx,dy;public uint extra; }
   [DllImport("user32.dll",SetLastError=true)]
   static extern bool RegisterRawInputDevices(ref MouseDevice dev,uint count,uint size);
   [DllImport("user32.dll")]
   static extern uint GetRawInputData(IntPtr input,uint command,out MousePacket packet,ref uint bytes,uint header);
   [DllImport("user32.dll",SetLastError=true)]
   static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint vk);
   [DllImport("user32.dll")]
   static extern bool UnregisterHotKey(IntPtr h,int id);
   static readonly uint DeviceBytes=(uint)Marshal.SizeOf(typeof(MouseDevice));
   static readonly uint PacketBytes=(uint)Marshal.SizeOf(typeof(MousePacket));
   static readonly uint HeaderBytes=(uint)Marshal.SizeOf(typeof(InputHeader));
   static ReaderMenu current;
   internal static Action<string> StateNotice;
   string dismissedBy;
   internal bool Timing{get{return popTimer!=null&&popTimer.Enabled;}}
   Timer popTimer; IntPtr watched,origin;
   bool mouseListening,escListening,shutting;
   internal int EscapeError{get;private set;}
   MouseButtons before;
   internal bool Watching{get{return watched!=IntPtr.Zero;}}
   internal bool HasMouseEvents{get{return mouseListening;}}
   internal bool HasEscape{get{return escListening;}}
   internal static bool IsDown(ushort flags){return (flags&DownMask)!=0;}
   internal bool InMenu(Point screen){
     if(!Bounds.Contains(screen))return false;
     var client=PointToClient(screen);
     return ClientRectangle.Contains(client)&&(Region==null||Region.IsVisible(client));
   }
   static bool MouseRegistration(IntPtr target){
     var device=new MouseDevice{page=1,usage=2,flags=target==IntPtr.Zero?Remove:InputSink,target=target};
     return RegisterRawInputDevices(ref device,1,DeviceBytes);
   }
   protected override void OnOpened(EventArgs e){
     base.OnOpened(e);
     if(!Visible||IsDisposed||!IsHandleCreated)return;
     if(current!=null&&current!=this)current.Dismiss(ToolStripDropDownCloseReason.AppClicked);
     StopWatching();
     dismissedBy=null;current=this;watched=Handle;origin=Native.GetForegroundWindow();
     before=Control.MouseButtons;
     mouseListening=MouseRegistration(watched);
     // Scope Escape to the popup instead of letting it cancel a pending task.
     escListening=RegisterHotKey(watched,EscapeId,0x4000,(uint)Keys.Escape);
     EscapeError=escListening?0:Marshal.GetLastWin32Error();
     if(popTimer==null){popTimer=new Timer{Interval=15};popTimer.Tick+=CheckPopup;}
     popTimer.Start();
     if(StateNotice!=null)StateNotice("opened mouse="+mouseListening+" esc="+escListening+" err="+EscapeError);
   }
   void StopWatching(){
     if(popTimer!=null)popTimer.Stop();
     if(mouseListening&&current==this)MouseRegistration(IntPtr.Zero);
     if(escListening&&watched!=IntPtr.Zero)UnregisterHotKey(watched,EscapeId);
     if(current==this)current=null;
     origin=watched=IntPtr.Zero;mouseListening=escListening=false;before=MouseButtons.None;
   }
   protected override void OnClosed(ToolStripDropDownClosedEventArgs e){
     StopWatching();
     if(StateNotice!=null)StateNotice("closed reason="+e.CloseReason+" via="+(dismissedBy??"default")+" watching="+Watching);
     base.OnClosed(e);
   }
   protected override void OnVisibleChanged(EventArgs e){
     if(!Visible)StopWatching();
     base.OnVisibleChanged(e);
   }
   protected override void OnHandleDestroyed(EventArgs e){StopWatching();base.OnHandleDestroyed(e);}
   protected override bool ProcessCmdKey(ref Message msg,Keys key){
     if(Watching&&key==Keys.Escape){Dismiss(ToolStripDropDownCloseReason.Keyboard);return true;}
     return base.ProcessCmdKey(ref msg,key);
   }
   internal void OutsidePress(Point screen,string cause="mouse"){
     if(Watching&&Visible&&!InMenu(screen)){dismissedBy=cause;Dismiss(ToolStripDropDownCloseReason.AppClicked);}
   }
   void CheckPopup(object sender,EventArgs e){
     if(!Watching||!Visible||IsDisposed){StopWatching();return;}
     // Pen, trackpad and remote sessions do not always deliver a raw packet.
     var now=Control.MouseButtons;var pressed=now&~before;before=now;
     if(pressed!=MouseButtons.None){OutsidePress(Cursor.Position,"button");if(!Watching)return;}
     CheckForeground(Native.GetForegroundWindow());
   }
   void CheckForeground(IntPtr fg){
     if(fg==IntPtr.Zero||fg==watched)return;
     if(origin==watched||origin==IntPtr.Zero){origin=fg;return;}
     if(fg!=origin){dismissedBy="switch";Dismiss(ToolStripDropDownCloseReason.AppFocusChange);}
   }
   void Dismiss(ToolStripDropDownCloseReason why){
     if(shutting||IsDisposed||!Visible)return;
     shutting=true;
     try{Close(why);}finally{shutting=false;}
   }
   protected override void WndProc(ref Message m){
     if(Watching&&m.Msg==WmHotkey&&(int)m.WParam==EscapeId){
       dismissedBy="escape";Dismiss(ToolStripDropDownCloseReason.Keyboard);m.Result=IntPtr.Zero;return;
     }
     if(Watching&&mouseListening&&m.Msg==WmInput){
       uint len=PacketBytes;MousePacket packet;
       uint actual=GetRawInputData(m.LParam,ReadPacket,out packet,ref len,HeaderBytes);
       bool down=actual==PacketBytes&&packet.header.kind==0&&IsDown(packet.buttons);
       base.WndProc(ref m);
       if(down&&Watching)OutsidePress(Cursor.Position);
       return;
     }
     base.WndProc(ref m);
   }
 }
}
