using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;
using UI=System.Windows.Automation.AutomationElement;
using Rect=System.Windows.Rect;

namespace SideRead {
 // Codex hosts history, the conversation and right-hand tabs inside the
 // same top-level document. Only the conversation owns the bottom composer.
 internal sealed class ChatViewport {
   internal UI Node,Editor;
   internal UI Document;
   internal string DocumentName;
   internal UI Scope;
   internal Rect Box,Field;
   internal float Scale;
   internal const string Panel="right-panel",Narrow="no-gutter";
   internal static int Left(Scan s){
     int left=Math.Max(s.Frame.L,s.MainX);
     if(s.Pane!=null)left=Math.Max(left,(int)Math.Ceiling(s.Pane.Box.Left));
     var b=s.Scroll.Box;
     if(!b.IsEmpty&&b.Width>0)left=Math.Max(left,(int)Math.Ceiling(b.Left));
     return left;
   }
   internal static int Right(Scan s){
     int right=s.Frame.Rt;
     if(s.Pane!=null)right=Math.Min(right,(int)Math.Floor(s.Pane.Box.Right));
     var b=s.Scroll.Box;
     if(!b.IsEmpty&&b.Width>0)right=Math.Min(right,(int)Math.Floor(b.Right));
     return right;
   }
   internal static bool Fits(Scan s){
     int left=Left(s),right=Right(s);
     bool endUnknown=s.BodyEnd==0&&s.EditWidth==0;
     return s.BodyX>left&&s.BodyX<right&&(endUnknown||s.BodyEnd<=right+8*s.Dpi);
   }
   internal static bool IsComposerCandidate(Rect b,Native.R frame,float z){
     return !b.IsEmpty&&b.Height>=6*z&&b.Width>160*z&&b.Top>frame.T+frame.Height*.54&&
       b.Bottom>frame.T+frame.Height*.70&&b.Top<frame.B&&b.Left>=frame.L-4*z&&b.Right<=frame.Rt+4*z;
   }
   internal static bool EnclosesChat(Rect b,Rect edit,Native.R frame,float z){
     if(b.IsEmpty||edit.IsEmpty||b.Height<frame.Height*.59||b.Height>frame.Height*1.04||
        b.Top>frame.T+frame.Height*.30||b.Bottom<frame.B-100*z||b.Width<edit.Width+4*z)return false;
     return b.Left<=edit.Left&&b.Right>=edit.Right&&b.Top<=edit.Top&&b.Bottom>=edit.Bottom-4*z&&
        Math.Abs((b.Left+b.Right)-(edit.Left+edit.Right))<=92*z;
   }
   internal static bool HasRightPanel(Rect box,Native.R frame,float z){
     return !box.IsEmpty&&box.Width>0&&frame.Rt-box.Right>72*z;
   }
   internal string BlockReason(Native.R frame){
     // A large strip to the right belongs to a preview, editor or terminal.
     // A history sidebar only moves the left edge and must not count here.
     if(HasRightPanel(Box,frame,Scale))return Panel;
     double margin=Math.Min(Field.Left-Box.Left,Box.Right-Field.Right)-20*Scale;
     if(margin<51*Scale||Box.Height<160*Scale)return Narrow;
     return null;
   }
   // Reuse a measured composer only in the same physical layout. A stale
   // provider falls back to discovery, never to guessed screen positions.
   internal ChatViewport Refresh(Scan s){
     try{
       if(Scale!=s.Dpi||!SameExtent(Box,Measure(),Scale))return null;
       var field=Editor.Current.BoundingRectangle;
       if(!IsComposerCandidate(field,s.Frame,Scale)||!EnclosesChat(Box,field,s.Frame,Scale)||Editor.Current.IsOffscreen)return null;
       return new ChatViewport{Editor=Editor,Field=field,Box=Box,Node=Node,Scope=Scope,Scale=Scale};
     }catch{return null;}
   }
   internal UI ConversationScope(){
     if(Scope!=null)return Scope;
     var current=Node;
     // Include the thread header and native rail but not the history list.
     for(int i=0;i<3;i++){
       UI parent=TreeWalker.ControlViewWalker.GetParent(current);
       if(parent==null)break;
       var b=parent.Current.BoundingRectangle;
       if(b.IsEmpty||Math.Abs(b.Left-Box.Left)>5*Scale||Math.Abs(b.Right-Box.Right)>5*Scale)break;
       current=parent;
       if(b.Top<Box.Top-12*Scale)break;
     }
     return Scope=current;
   }
   internal static ChatViewport Locate(Scan s){
     var candidates=new List<UI>();
     var req=new CacheRequest();req.Add(UI.BoundingRectangleProperty);req.Add(UI.IsOffscreenProperty);
     using(req.Activate()){
       foreach(UI n in s.Document.FindAll(TreeScope.Descendants,new PropertyCondition(UI.ControlTypeProperty,ControlType.Edit))){
         if(!n.Cached.IsOffscreen&&IsComposerCandidate(n.Cached.BoundingRectangle,s.Frame,s.Dpi))candidates.Add(n);
       }
     }
     // Prefer the chat on the left to a larger input in a right-hand tool.
     foreach(var edit in candidates.OrderBy(n=>n.Cached.BoundingRectangle.Left)){
       try{
         Rect field=edit.Cached.BoundingRectangle;
         UI a=edit;
         for(int depth=0;depth<12;depth++){
           a=TreeWalker.ControlViewWalker.GetParent(a,req);
           if(a==null||a.Cached.IsOffscreen)break;
           Rect b=a.Cached.BoundingRectangle;
           if(EnclosesChat(b,field,s.Frame,s.Dpi)){
             return new ChatViewport{Node=a,Editor=edit,Box=b,Field=field,Scale=s.Dpi};
           }
           if(!b.IsEmpty&&b.Width>=s.Frame.Width-2&&b.Height>=s.Frame.Height-2)break;
         }
       }catch(ElementNotAvailableException){}
     }
     return null;
   }
   internal static bool SameExtent(Rect old,Rect current,double z){
     return !old.IsEmpty&&!current.IsEmpty&&current.Width>0&&current.Height>0&&
       Math.Abs(current.Left-old.Left)<=2*z&&Math.Abs(current.Right-old.Right)<=2*z&&
       Math.Abs(current.Top-old.Top)<=3*z&&Math.Abs(current.Bottom-old.Bottom)<=3*z;
   }
   // Called from a worker only. No page walk, title matching or message reads.
   internal Rect Measure(){
     try{return Node.Current.BoundingRectangle;}catch{return Rect.Empty;}
   }
   internal bool Matches(){
     if(!SameExtent(Box,Measure(),Scale))return false;
     try{
       if(Document!=null&&(Document.Current.Name??"")!=DocumentName)return false;
       var b=Editor.Current.BoundingRectangle;
       // A wrapping prompt changes the height of the editor, not the gutter.
       return !b.IsEmpty&&b.Width>0&&Math.Abs(Field.Left-b.Left)<4*Scale&&Math.Abs(Field.Right-b.Right)<4*Scale;
     }catch{return false;}
   }
 }

 // Keep both windows off-screen while the divider moves. Rebuild only once
 // the new chat rectangle settles. Do not change saved placement or selection.
 internal sealed class LayoutPause {
   internal ChatViewport Watch;
   internal string Reason;
   internal bool Active{get{return Reason!=null;}}
   internal bool Moving{get{return Reason=="resizing";}}
   Rect measured=Rect.Empty;
   long stableAt;
   internal void Park(ChatViewport pane,string reason){
     Watch=pane;Reason=reason;measured=pane==null?Rect.Empty:pane.Box;stableAt=0;
   }
   internal void Clear(){Park(null,null);}
   internal bool Ready(Rect b,Native.R frame,long now){
     // A discarded provider cannot settle. Find the replacement once,
     // without paying the resize debounce on every thread change.
     if(b.IsEmpty||b.Width<=0||b.Height<=0)return true;
     if(Watch!=null&&ChatViewport.HasRightPanel(b,frame,Watch.Scale)){
       Reason=ChatViewport.Panel;measured=b;stableAt=0;return false;
     }
     // The original, full-size conversation has returned. SamePage will
     // check its identity before anything is allowed to show again.
     if(Reason==ChatViewport.Panel&&Watch!=null&&ChatViewport.SameExtent(Watch.Box,b,Watch.Scale))return true;
     if(!Moving){
       if(Reason!=ChatViewport.Panel&&Watch!=null&&ChatViewport.SameExtent(Watch.Box,b,Watch.Scale))return false;
       Reason="resizing";measured=b;stableAt=now+75;return false;
     }
     if(stableAt==0||b!=measured){measured=b;stableAt=now+75;return false;}
     return now>=stableAt;
   }
 }
}
