using System;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public class UsageDay {
 public DateTime Date;
 public long Characters,ComputerMs;
}
partial class Hifumi {
 [DllImport("wtsapi32.dll")]static extern bool WTSRegisterSessionNotification(IntPtr window,int flags);
 [DllImport("wtsapi32.dll")]static extern bool WTSUnRegisterSessionNotification(IntPtr window);
 bool sessionLocked,watchSession;
 void SessionBoundary(bool locked,DateTime now){
  if(sessionLocked==locked&&!life.CarePaused)return;
  sessionLocked=life.CarePaused=locked;
  fieldKey=null;usageTick=-1;wasUsing=false;
  typingUntil=motionUntil=editorUntil=0;candidateSince=-1;
  careKind=careAction=0;careNext=0;
  if(careCard!=null)careCard.Hide();
  if(!locked){
   life.Drink=now.AddMinutes(life.Water);
   life.Stand=now.AddMinutes(life.Chair);
  }
  Store();
 }
 void SessionFallback(object sender,Microsoft.Win32.SessionSwitchEventArgs e){
  var reason=e.Reason;
  if(reason!=Microsoft.Win32.SessionSwitchReason.SessionLock&&reason!=Microsoft.Win32.SessionSwitchReason.SessionUnlock)return;
  try{BeginInvoke((Action)delegate{SessionBoundary(reason==Microsoft.Win32.SessionSwitchReason.SessionLock,DateTime.Now);});}catch(InvalidOperationException){}
 }
 UsageDay Day(DateTime when,bool add){
  var date=when.Date;
  for(int i=life.Days.Count-1;i>=0;i--)if(life.Days[i].Date==date)return life.Days[i];
  var day=new UsageDay{Date=date};if(add)life.Days.Add(day);return day;
 }
 long usageTick=-1,usageSaved;
 bool wasUsing,usageDirty;
 bool UsingComputer{get{
  if(sessionLocked||!life.Statistics||!life.FollowTyping||hidden||covered||drag||edge!=0||asleep)return false;
  int id=DisplayPose;return id==17||id==25;
 }}
 void TrackUsage(DateTime now,long tick,bool active){
  long dt=tick-usageTick;
  if(wasUsing&&usageTick>=0&&dt>0&&dt<=2000){
   long today=Math.Min(dt,now.TimeOfDay.Ticks/TimeSpan.TicksPerMillisecond);
   if(today<dt)Day(now.AddDays(-1),true).ComputerMs+=dt-today;
   if(today>0)Day(now,true).ComputerMs+=today;
   usageDirty=true;
  }
  usageTick=tick;wasUsing=active;
  if(usageDirty&&tick-usageSaved>=30000){Store();usageSaved=tick;usageDirty=false;}
 }
 // Numeric length only. Never request Value, GetText, selections or keystroke data.
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
 static int TextLengthOnly(AutomationElement e){
  if(e==null||e.Current.IsPassword)return -1;
  var info=e.Current;
  if(info.NativeWindowHandle!=0&&info.ControlType==ControlType.Edit&&
    (info.ClassName=="Edit"||info.ClassName.StartsWith("WindowsForms10.EDIT",StringComparison.OrdinalIgnoreCase))){
   IntPtr result;
   if(SendMessageTimeout(new IntPtr(info.NativeWindowHandle),14,IntPtr.Zero,IntPtr.Zero,2,60,out result)!=IntPtr.Zero)return result.ToInt32();
  }
  object pattern;
  if(!e.TryGetCurrentPattern(TextPattern.Pattern,out pattern))return -1;
  var range=((TextPattern)pattern).DocumentRange;
  int length=range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,32768);
  return length>=32768?-1:length;
 }
 string fieldKey;
 int fieldLength=-1;
 long fieldTick;
 void NoteLength(string key,int length,long tick,DateTime now,bool typing){
  if(sessionLocked||!life.Statistics||!life.FollowTyping||key==null||length<0){fieldKey=null;fieldLength=-1;return;}
  int delta=length-fieldLength;
  if(typing&&fieldLength>=0&&fieldKey==key&&tick-fieldTick<=1500&&delta>0&&delta<=32){
   Day(now,true).Characters+=delta;usageDirty=true;
  }
  fieldKey=key;fieldLength=length;fieldTick=tick;
 }
 static string Duration(long ms){
  var t=TimeSpan.FromMilliseconds(ms);
  return ((int)t.TotalHours).ToString("00")+":"+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00");
 }
 static int UsageTest(){
  using(var p=new Hifumi(true)){
   p.simulated=Point.Empty;p.previewTime=1000;p.editorUntil=9000;
   DateTime now=new DateTime(2026,12,31,23,59,59,750);
   if(!p.UsingComputer)return 240;
   p.TrackUsage(now,1000,true);p.life.ShakeSit=true;if(!p.UsingComputer)return 241;
   p.TrackUsage(now.AddMilliseconds(500),1500,true);
   p.TrackUsage(now.AddSeconds(5),6000,false);
   if(p.Day(now,false).ComputerMs!=250||p.Day(now.AddDays(1),false).ComputerMs!=250)return 242;
   p.NoteLength("a",12,1000,now,false);p.NoteLength("a",15,1200,now,true);
   p.NoteLength("a",14,1400,now,true);p.NoteLength("b",30,1600,now,true);
   p.NoteLength("b",150,1800,now,true);p.NoteLength(null,-1,2000,now,true);
   if(p.Day(now,false).Characters!=3)return 243;
   using(var box=new TextBox{Text="日富美"}){
    var e=AutomationElement.FromHandle(box.Handle);
    if(TextLengthOnly(e)!=3)return 244;
   }
   p.hidden=true;if(p.UsingComputer)return 245;p.hidden=false;
   p.life.Statistics=false;if(p.UsingComputer)return 246;p.life.Statistics=true;
   using(var ms=new System.IO.MemoryStream()){xml.Serialize(ms,p.life);ms.Position=0;p.life=(Journal)xml.Deserialize(ms);}
   if(p.Day(now,false).Characters!=3)return 247;
   p.life.Drink=p.life.Stand=now;p.RefreshCare(now);if(p.careKind==0)return 248;
   p.SessionBoundary(true,now);p.RefreshCare(now.AddHours(2));if(p.careKind!=0||p.UsingComputer||p.DueCare(now.AddHours(2))!=0)return 249;
   p.SessionBoundary(false,now.AddHours(2));if(p.life.Drink!=now.AddMinutes(165)||p.life.Stand!=now.AddMinutes(180)||p.life.LastDrink!=DateTime.MinValue)return 250;
   p.Day(DateTime.Today,true).Characters=1234;p.Day(DateTime.Today,true).ComputerMs=4791000;
   using(var home=new Home(p)){
    home.Page(4);home.Location=new Point(-12000,-12000);home.ShowInTaskbar=false;home.StartPosition=FormStartPosition.Manual;home.Show();home.Refresh();
    using(var b=new Bitmap(home.Width,home.Height)){home.DrawToBitmap(b,home.ClientRectangle);b.Save("work/usage335.png",System.Drawing.Imaging.ImageFormat.Png);}
   }
  }
  return 0;
 }
}
