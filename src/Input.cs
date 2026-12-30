using System;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Automation;
partial class Hifumi {
 long editorUntil,motionUntil,nextProbe;
 bool Laptop { get{return life.FollowTyping&&(Typing||tNow<editorUntil);} }
 // Inspect only editable role and read-only flags, never control values or text.
 static bool Editable(AutomationElement e,bool unused){
  for(int i=0;i<5&&e!=null;i++){
   var type=e.Current.ControlType;
   if(!e.Current.IsEnabled)return false;
   if(type==ControlType.Button||type==ControlType.MenuItem||type==ControlType.Hyperlink)return false;
   if(type==ControlType.Edit||type==ControlType.Document||type==ControlType.ComboBox||type==ControlType.Custom){
    object ro=e.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true);
    if(ro is bool)return !(bool)ro;
    if(type==ControlType.Edit)return true;
    if(type==ControlType.Document){
     if(!e.Current.HasKeyboardFocus||!e.Current.IsKeyboardFocusable)return false;
     object pattern;
     if(e.TryGetCurrentPattern(TextPattern.Pattern,out pattern)){
      object attr=((TextPattern)pattern).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
      if(attr is bool)return !(bool)attr;
     }
     return false;
    }
   }
   if(type==ControlType.Window)break;
   e=TreeWalker.RawViewWalker.GetParent(e);
  }
  return false;
 }
 bool probing;
 long standSince,sitUntil,candidateSince=-1;
 IntPtr candidate;
 void SeatClock(long t){
  if(asleep||IsFocusing||fixedPose>=0||hidden||covered||edge!=0||drag){
   standSince=t;sitUntil=0;return;
  }
  if(t<sitUntil){standSince=t;return;}
  if(t-standSince>=480000&&!Laptop&&!Working&&!ailyBusy&&t>=celebrate&&!Busy){
   sitUntil=t+75000;standSince=t;Normal();
  }
 }
 void NoteFocus(IntPtr window,bool ready,long t){
  if(!ready||window==IntPtr.Zero){candidateSince=-1;return;}
  if(candidateSince<0||candidate!=window){candidate=window;candidateSince=t;return;}
  if(t-candidateSince>=280)editorUntil=t+1450;
 }
 void ProbeEditor(Point p,long t){
  if(sessionLocked||!life.FollowTyping||edge!=0||down||asleep||hidden||covered||t<nextProbe||probing)return;
  var window=GetForegroundWindow();nextProbe=t+(life.Eco&&idleMs>=60000?900:210);probing=true;
  bool measure=life.Statistics;
  ThreadPool.QueueUserWorkItem(delegate{
   bool ready=false;string key=null;int length=-1;
   try{
    var e=AutomationElement.FocusedElement;
    ready=e!=null&&e.Current.HasKeyboardFocus&&Editable(e,false);
    if(ready&&measure&&!e.Current.IsPassword){
     var id=e.GetRuntimeId();
     if(id!=null&&id.Length>0){
      key=window.ToString()+"/"+string.Join(".",Array.ConvertAll(id,n=>n.ToString()));
      length=TextLengthOnly(e);
     }
    }
   }catch(Exception){}
   try{BeginInvoke((Action)delegate{
    probing=false;
    if(sessionLocked||!life.FollowTyping||asleep||hidden||covered||edge!=0||down||window!=GetForegroundWindow()){candidateSince=-1;fieldKey=null;return;}
    NoteFocus(window,ready,tNow);
    NoteLength(key,length,tNow,DateTime.Now,Typing);
   });}catch(InvalidOperationException){}
  });
 }
 static int InputTest(){
  using(var box=new TextBox())using(var button=new Button()){
   var edit=AutomationElement.FromHandle(box.Handle);
   if(!Editable(edit,false))return 61;
   box.ReadOnly=true;
   if(Editable(edit,true))return 62;
   if(Editable(AutomationElement.FromHandle(button.Handle),false))return 63;
  }
  using(var sheet=new Bitmap(780,540))using(var g=Graphics.FromImage(sheet))using(var pet=new Hifumi(true)){
   g.Clear(Color.LavenderBlush);
   pet.simulated=Point.Empty;pet.center=new Point(500,500);
   pet.NoteFocus(new IntPtr(1),true,10);if(pet.editorUntil!=0)return 76;
   pet.NoteFocus(new IntPtr(1),true,320);if(pet.editorUntil!=1770)return 77;
   pet.NoteFocus(IntPtr.Zero,false,400);if(pet.editorUntil!=1770)return 78;
   pet.editorUntil=0;pet.previewTime=480001;pet.SeatClock(pet.tNow);
   if(pet.DisplayPose!=18)return 79;pet.previewTime+=76000;pet.SeatClock(pet.tNow);if(pet.DisplayPose==18)return 80;
   pet.jobs=1;pet.BeginFocus(false);pet.KeyboardActivity();pet.UpdateIdle(190000);
   if(pet.DisplayPose!=25)return 81;pet.previewTime+=3400;if(pet.DisplayPose!=26)return 82;
   pet.jobs=0;if(pet.DisplayPose!=18)return 83;pet.StopFocus();pet.sitUntil=0;pet.jobs=0;
   foreach(int skin in new int[]{0,1}){
    pet.style=skin;pet.previewTime=1000;pet.editorUntil=10000;pet.previous=-1;pet.typingUntil=pet.motionUntil=0;
    if(pet.DisplayPose!=17||pet.Typing)return 64;
    Rectangle r;
    using(var still=pet.Frame(out r)){
     pet.previewTime=1500;pet.KeyboardActivity();
     if(!pet.Typing||pet.DisplayPose!=17)return 65;
     pet.previewTime=1560;
     using(var moving=pet.Frame(out r))if(SamePixels(still,moving))return 66;
     pet.previewTime=1900;
     using(var paused=pet.Frame(out r))if(!SamePixels(still,paused))return 67;
     pet.previewTime=4300;
     using(var paused=pet.Frame(out r))if(!SamePixels(still,paused))return 68;
    }
    pet.UpdateIdle(179999);if(pet.DisplayPose!=17)return 69;
    pet.jobs=1;pet.UpdateIdle(180000);if(pet.DisplayPose!=7)return 70;
    pet.previewTime+=2301;if(pet.DisplayPose!=15)return 71;
    pet.celebrate=pet.tNow+400;if(pet.DisplayPose!=1)return 74;
    pet.previewTime+=500;if(pet.DisplayPose!=15)return 75;
    pet.celebrate=0;pet.UpdateIdle(1);if(pet.DisplayPose!=6)return 72;pet.jobs=0;
    int col=0;
    foreach(int poseId in new int[]{17,7,15}){
     var sprite=pet.Sprite(poseId);
     int width=240*sprite.Width/sprite.Height;
     g.DrawImage(sprite,130+260*col-width/2,15+skin*270,width,240);col++;
    }
   }
   sheet.Save("work/idle28.png",System.Drawing.Imaging.ImageFormat.Png);
   pet.UpdateIdle(190000);pet.KeyboardActivity();if(pet.asleep||pet.DisplayPose!=17)return 73;
  }
  using(var p=new Hifumi(true))using(var sheet=new Bitmap(720,560))using(var g=Graphics.FromImage(sheet)){
   g.Clear(Color.LavenderBlush);p.simulated=Point.Empty;
   for(int i=0;i<4;i++){
    p.style=i%2;bool sit=i>=2;int cy=new[]{246,171,385,390}[i];
    p.strokeStart=0;p.motionUntil=600;p.farFirst=false;
    using(var still=new Bitmap(400,480,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
     using(var painter=Graphics.FromImage(still))painter.DrawImageUnscaled(p.Sprite(sit?25:17),0,0);
     int col=0;
     foreach(int ms in new[]{0,100,310}){
      using(var frame=still.Clone(new Rectangle(0,0,400,480),still.PixelFormat)){
       p.TypeHands(frame,400,480,ms,sit);
       if(SamePixels(still,frame)!=(ms==0))return 188;
       for(int y=0;y<480;y++)for(int x=0;x<400;x++)
        if((y<cy-40||y>=cy+18||x<150||x>254)&&still.GetPixel(x,y)!=frame.GetPixel(x,y))return 189;
       g.DrawImage(frame,new Rectangle(col++*240,i*140,240,140),new Rectangle(135,cy-35,120,70),GraphicsUnit.Pixel);
      }
     }
    }
   }
   sheet.Save("work/key-hands.png",System.Drawing.Imaging.ImageFormat.Png);
  }
  return 0;
 }
 static bool SamePixels(Bitmap a,Bitmap b){
  if(a.Size!=b.Size)return false;
  for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)if(a.GetPixel(x,y)!=b.GetPixel(x,y))return false;
  return true;
 }
}
