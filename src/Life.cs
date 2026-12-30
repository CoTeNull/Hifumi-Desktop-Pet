using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Runtime.InteropServices;
using System.Xml.Serialization;

public class Todo { public string Title;public bool Done,Rewarded;public DateTime Due; public bool Notified; }
public class Journal {
 public bool Statistics=true,CarePaused;
 public List<UsageDay> Days=new List<UsageDay>();
 public bool ShakeSit;
 public bool Eco=true;
 public int PhoneWidth=392,PhoneHeight=674;
 public List<string> Results=new List<string>();
 public string Name="日富美";
 public int Coins=15,Bond=0,Water=45,Chair=60,Minutes=25,Break=5,Activity=1,Talk=1,Completed,Seconds;
 public bool FollowTyping=true,LinkCodex=true,AlwaysOpen;
 public bool Pin=true,Silent,Sound=true,Full=true,Rest,Paused,Pass;
 public DateTime End,Drink,Stand,LastPet,LastDrink,LastStand;
 public List<Todo> Tasks=new List<Todo>();
}
partial class Hifumi {
 Journal life=new Journal();
 string journal=Path.Combine(Path.GetDirectoryName(cfg),"companion.xml");
 Timer heartbeat=new Timer();
 Home home; Speech speech;
 bool hidden,covered;
 int lastAction=-1;
 int taps;long lastTap=-4000,said,clearAt,hoverAt=-1,nearAgain;
 string recent="今天也请多关照……";Queue<string> notes=new Queue<string>();
 bool IsFocusing {get{return life.End!=DateTime.MinValue&&!life.Rest&&!life.Paused;}}
 bool Busy {get{return panel!=null&&panel.Visible||home!=null&&home.Visible;}}
 static XmlSerializer xml=new XmlSerializer(typeof(Journal));
 bool journalBlocked;
 string recoveryNotice;
 static void AtomicWrite(string path,Action<Stream> write){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string temp=path+".tmp";
  using(var file=File.Create(temp))write(file);
  if(File.Exists(path))File.Replace(temp,path,path+".bak");
  else File.Move(temp,path);
 }
 T Recover<T>(string path,Func<string,T> read,out bool blocked) where T:class {
  blocked=false;bool damaged=false;
  foreach(string file in new[]{path,path+".tmp",path+".bak"}){
   if(!File.Exists(file))continue;
   try{
    T data=read(file);
    if(data==null)throw new InvalidDataException();
    if(file!=path){
     File.Copy(file,path,false);
     recoveryNotice="已从备份恢复"+(path==cfg?"外观。":"陪伴记录。");
    }
    return data;
   }catch(Exception ex){
    if(!(ex is InvalidOperationException||ex is InvalidDataException||ex is FormatException||ex is OverflowException)){
     blocked=true;break;
    }
    try{File.Move(file,file+".damaged-"+Guid.NewGuid().ToString("N"));damaged=true;}
    catch{blocked=true;break;}
   }
  }
  if(damaged||blocked)recoveryNotice=blocked?"存档暂时不可用，已暂停写入。":"损坏文件保留在 Data 目录，已使用默认设置。";
  return null;
 }
 void Store(){
  if(simulated.HasValue||journalBlocked)return;
  try{AtomicWrite(journal,f=>xml.Serialize(f,life));}
  catch{recent="本次更改未能保存，请检查本地目录。";}
 }
 void LoadLife(){
  var restored=Recover(journal,path=>{
   using(var f=File.OpenRead(path))return (Journal)xml.Deserialize(f);
  },out journalBlocked);
  if(restored==null)fixedPose=-1;
  else life=restored;
  if(recoveryNotice!=null)recent=recoveryNotice;
  life.Minutes=Clip(life.Minutes,1,180);life.Break=Clip(life.Break,1,60);
  life.Activity=Clip(life.Activity,0,2);life.Talk=Clip(life.Talk,0,2);
  life.Water=Clip(life.Water,0,360);life.Chair=Clip(life.Chair,0,360);
  if(string.IsNullOrWhiteSpace(life.Name))life.Name="日富美";
  if(life.Name.Length>8)life.Name=life.Name.Substring(0,8);
  if(life.Days==null)life.Days=new List<UsageDay>();life.Days.RemoveAll(d=>d==null);
  life.Tasks.RemoveAll(t=>t==null);
  if(life.Drink==DateTime.MinValue)life.Drink=DateTime.Now.AddMinutes(life.Water);
  if(life.Stand==DateTime.MinValue)life.Stand=DateTime.Now.AddMinutes(life.Chair);
  TopMost=life.Pin;
 }
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetLong(IntPtr h,int n);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetLong(IntPtr h,int n,int value);
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint code);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder b,int length);
 bool Fullscreen(){
  var h=GetForegroundWindow();Rectangle r;if(h==IntPtr.Zero||h==Handle||!GetWindowRect(h,out r))return false;
  var n=new System.Text.StringBuilder(128);GetClassName(h,n,128);
  if(n.ToString()=="WorkerW"||n.ToString()=="Progman"||n.ToString()=="Shell_TrayWnd")return false;
  var a=Screen.FromPoint(center).Bounds;
  return r.X==a.Left&&r.Y==a.Top&&r.Width==a.Right&&r.Height==a.Bottom;
 }
 void ApplyPass(){int flags=GetLong(Handle,-20);SetLong(Handle,-20,life.Pass?flags|32:flags&~32);}
 bool shortcut;
 // We register only the keyboard device class. Never request the raw keyboard payload.
 [StructLayout(LayoutKind.Sequential)]
 struct DeviceNotice {public ushort page,usage;public uint flags;public IntPtr target;}
 [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref DeviceNotice device,uint count,uint size);
 bool listening;
 long typingUntil;
 bool Typing{get{return life.FollowTyping&&tNow<typingUntil;}}
 bool Listen(bool on){
  typingUntil=motionUntil=editorUntil=0;
  if(on==listening)return true;
  var device=new DeviceNotice{page=1,usage=6,flags=on?0x100u:1u,target=on?Handle:IntPtr.Zero};
  if(!RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf(typeof(DeviceNotice))))return false;
  listening=on;return true;
 }
 void KeyboardActivity(){
  if(!life.FollowTyping||hidden||covered||edge!=0||down)return;
  bool first=tNow>=motionUntil;
  if(first){strokeStart=tNow;farFirst=!farFirst;}
  asleep=false;typingUntil=tNow+((Working||ailyBusy)&&tNow<editorUntil?3200:1800);motionUntil=tNow+220;
  if(first&&listening){tick.Interval=16;}
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x02B1){
   int reason=m.WParam.ToInt32();
   if(reason==7||reason==8)SessionBoundary(reason==7,DateTime.Now);
  }
  if(m.Msg==0xff&&!sessionLocked){
   if(!watchClicks){if(listening)KeyboardActivity();}
   else HandleActivity(m.LParam);
  }
  if(m.Msg==0x312&&m.WParam.ToInt32()==711){Toggle();return;}base.WndProc(ref m);
 }
 void Toggle(){hidden=!hidden;SyncVisibility();}
 void SyncVisibility(){
  if(hidden||covered){if(careCard!=null)careCard.Hide();if(resultBubble!=null)resultBubble.Hide();if(Visible){HideSpeech();Hide();}return;}
  if(!Visible){Show();PaintPet();RefreshResult();}
 }
 void StartLife(){
  watchSession=WTSRegisterSessionNotification(Handle,0);
  if(!watchSession)Microsoft.Win32.SystemEvents.SessionSwitch+=SessionFallback;
  if(life.CarePaused)SessionBoundary(false,DateTime.Now);
  if(life.ShakeSit&&edge==0)HoldSeat(tNow,false);
  LoadAily();Sprite(18);WarmDrop();if(life.FollowTyping){Sprite(17);Sprite(6);Listen(true);}ToggleLink();shortcut=RegisterHotKey(Handle,711,3,(uint)Keys.H);ApplyPass();
  heartbeat.Interval=500;heartbeat.Tick+=(s,e)=>{Pulse();MaintainSession();};heartbeat.Start();
  if(recoveryNotice!=null){Normal();Say(recoveryNotice);return;}
  if(edge!=0){Normal();return;}if(edge==0&&fixedPose<0&&!IsFocusing){Flash(8,3000);if(life.Talk>0)Say(Greeting(DateTime.Now.Hour));}
  else Normal();
 }
 void StopLife(){if(watchSession)WTSUnRegisterSessionNotification(Handle);else Microsoft.Win32.SystemEvents.SessionSwitch-=SessionFallback;if(careCard!=null)careCard.Dispose();WatchResults(false);if(resultBubble!=null)resultBubble.Dispose();if(ailyForm!=null)ailyForm.Dispose();Listen(false);if(watcher!=null)watcher.Dispose();watcher=null;if(shown!=null)shown.Dispose();if(outgoing!=null)outgoing.Dispose();foreach(var b in blinkFrames)if(b!=null)b.Dispose();heartbeat.Stop();UnregisterHotKey(Handle,711);Store();HideSpeech();if(speech!=null)speech.Dispose();if(home!=null)home.Dispose();}
 string Greeting(int hour){return hour<6?"……还醒着呀。明天再继续，好吗？":hour<11?"早……早上好。今天也一起加油。":hour<14?"午饭……记得吃哦。":hour<18?"下午好。要一起画点什么吗？":hour<22?"辛苦了……今天过得怎么样？":"有点困了……你也别太晚哦。";}
 [StructLayout(LayoutKind.Sequential)]struct LastAction{public uint size,time;}
 [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastAction data);
 uint idleMs;bool asleep;int previousHour=DateTime.Now.Hour;
 void Presence(){
  var data=new LastAction{size=8};
  if(GetLastInputInfo(ref data))idleMs=unchecked((uint)Environment.TickCount-data.time);
  UpdateIdle(idleMs);
 }
 long sleepAt;
 void UpdateIdle(uint elapsed){
  if(elapsed<180000||fixedPose>=0||IsFocusing){
   if(asleep){asleep=false;Normal();if(!Working&&!Laptop&&fixedPose<0&&!IsFocusing)Flash(8,1600);}
   return;
  }
  if(hidden||covered||edge!=0||down||asleep)return;
  asleep=true;sleepAt=tNow+2300;editorUntil=typingUntil=motionUntil=0;


 }
 int RestTime(){return life.Activity==2?rng.Next(6000,11000):life.Activity==0?rng.Next(35000,55000):rng.Next(15000,25000);}
 long blinkAt=2600; bool blinking;
 Bitmap[] blinkFrames=new Bitmap[2];
 Bitmap Blink(int s){
  if(blinkFrames[s]!=null)return blinkFrames[s];
  int saved=style;style=s;
  Bitmap idle=Sprite(0),smile=Sprite(1);
  var blink=new Bitmap(idle);
  using(var g=Graphics.FromImage(blink)){
   var eyes=s==0?new Rectangle(176,95,91,50):new Rectangle(184,47,45,24);
   g.DrawImage(smile,eyes,eyes,GraphicsUnit.Pixel);
  }
  style=saved;return blinkFrames[s]=blink;
 }
 void PoseFrame(Graphics g,Bitmap b,int w,int h,long t,int id){
  Breathe(g,blinking&&id==0&&b==Sprite(0)?Blink(style):b,w,h,t);
 }
 // Keep the original two banks of 32 sprite keys intact. Extra poses start at 64.
 const int Daydream=64,PlaySojiro=65;
 long idleNext,idleEnd;
 int seatIdle=18,lastSeatIdle;
 void ResetSeatIdle(){idleNext=idleEnd=0;seatIdle=18;}
 void SeatedLife(long t){
  if(!Seated||hidden||covered||asleep||drag||edge!=0||WhileSeated(ActivityPose)!=18||
    (dropped&&(riseAt>=0||t-dropAt<1700))){ResetSeatIdle();return;}
  if(idleNext==0){idleNext=t+rng.Next(5500,9500);return;}
  if(t<idleNext)return;
  seatIdle=lastSeatIdle==0?(rng.Next(2)==0?Daydream:PlaySojiro):lastSeatIdle==Daydream?PlaySojiro:Daydream;
  lastSeatIdle=seatIdle;
  idleEnd=t+(seatIdle==Daydream?6800:9100);
  idleNext=idleEnd+RestTime();
  if(!IsFocusing&&seatIdle==PlaySojiro)Chatter("宗次郎……小爪子，借我握一下。");
 }
 string lastReply="";
 string Reply(params string[] lines){
  int i=rng.Next(lines.Length);
  if(lines[i]==lastReply)i=(i+1)%lines.Length;
  return lastReply=lines[i];
 }
 string TapLine(bool head){
  int id=DisplayPose;
  if(id==PlaySojiro||id==2)return Reply("嘘……它在我手心打哈欠呢。","宗次郎，跟人家打个招呼……嗯，辛苦啦。","你也想摸摸它吗？……轻一点哦。");
  if(id==Daydream)return Reply("……啊。你叫我？","在想……要是把宗次郎画成勇者的话……","刚才那朵云……有点像饭团。");
  if(id==SeatedPhone||id==3)return Reply("那个……我打字说，好吗？","这张宗次郎的照片……想给你看。","……发出去之前，再读一遍。");
  if(id==25||id==17)return Reply("嗯……我跟得上。","你打字的声音……听着很安心。");
  if(IsFocusing)return Reply("嗯。……我会安静一点的。","慢慢来……我陪你。");
  if(head&&life.Bond>9)return Reply("……能再摸一下吗？","是你呀……那，就再一下。","……今天也辛苦啦。");
  if(head)return Reply("嗯……有点痒。","啊……蝴蝶结要歪了。","……欸？是在夸我吗？");
  if(Seated)return Reply("旁边……还有空位。","坐一会儿吧……这里很安静。","……腿有一点点麻。");
  return Reply("诶……找我吗？","刚才……想跟你打招呼来着。","那个……你喜欢刺猬吗？","嗯……我在听。");
 }
 void Live(long t){
  if(!dropped)SeatClock(t);
  SeatedLife(t);if(dropped||Seated)return;
  if(hidden||covered||Laptop||asleep||Working||tNow<celebrate||IsFocusing||t<sitUntil||ailyBusy)return;
  blinking=pose==0&&t>=blinkAt&&t<blinkAt+155;if(t>=blinkAt+155)blinkAt=t+rng.Next(3100,6500);
  if(panel!=null&&panel.Visible)return;
  if(fixedPose<0&&!IsFocusing&&pose==0&&Actual().Contains(Pointer)&&t>nearAgain){
   if(hoverAt<0)hoverAt=t;
   if(t-hoverAt>1450){Flash(5,2000);nearAgain=t+19000;hoverAt=-1;}
  }else hoverAt=-1;
  if(t<until)return;
  if(fixedPose>=0||IsFocusing){Normal();return;}


  if(pose==7){Flash(15,4800);return;}
  if(pose==5&&rng.Next(2)==0){Flash(1,1800);return;}
  if(pose==2){Flash(3,2800);Chatter("消息  ·  刚才它在我手心睡着啦 (｡･ω･｡)");return;}
  if(pose==13){Flash(1,1600);return;}
  if(pose==4){Flash(3,3000);Chatter("刚才没好意思说……谢谢你呀 (〃▽〃)");return;}
  if(pose!=0){Normal();return;}
  int hour=DateTime.Now.Hour;
  int[] acts={2,6,3,5,8,16,1,7,hour<6||hour>=22?15:hour>=11&&hour<14?16:6};
  int id;
  do{id=acts[rng.Next(acts.Length)];}while(id==lastAction);
  lastAction=id;
  Flash(id,id==6?10000:id==7?2700:5600);
  if(id==1)Chatter(Reply("嘿嘿，刚好想到一件开心的事。","一起坐一会儿，也很好呀。"));
  if(id==16)Chatter(Reply("我去接杯水，你要一起吗？","慢慢喝一口，再接着忙吧。"));
  if(id==2)Chatter(life.Bond>=12?"宗次郎……好像记得你的声音呢。":"嘘……宗次郎睡着了。");
  if(id==3)Chatter("消息  ·  今天的进度也很棒！(๑•̀ㅂ•́)و");

  if(id==6)Chatter("这条线……再改一点点。");
  if(id==8)Chatter(Greeting(DateTime.Now.Hour));
 }
 void Chatter(string text){if(life.Talk>0&&tNow-said>(life.Talk==1?65000:22000))Say(text);}
 void Tap(){
  taps=tNow-lastTap<1800?taps+1:1;lastTap=tNow;
  if(taps>=4){Flash(14,2900);Say(Reply("……再戳的话，我要躲起来了。","呜……让我缓一下。"));return;}
  if(taps>1){Flash(4,2300);Say(Reply("别、别一直看着我……","……这样，会害羞的。","我、我听见啦……"));return;}
  bool head=press.Y<center.Y-H*(style==0?.135:.29);
  if(head&&(DateTime.Now-life.LastPet).TotalMinutes>=1){life.Bond++;life.LastPet=DateTime.Now;Store();}
  bool side=!head&&!Seated&&DisplayPose==0&&Math.Abs(press.X-center.X)>H*.09;
  string line=side?Reply("呀，碰到我的手啦。","拉拉手……就一下哦。"):TapLine(head);
  if(!Seated)Flash(side?8:head?1:5,2200);
  Say(line);
 }
 void Snack(){
  if(life.Coins<3){Say("金币不够啦。完成一条待办就够了。");return;}
  life.Coins-=3;life.Bond+=2;Store();if(edge!=0)Reset();Flash(13,3900);Say("曲奇……好好吃。给你留一半。");
 }
 void Complete(Todo t){
  t.Done=!t.Done;if(t.Done&&!t.Rewarded){t.Rewarded=true;life.Coins+=3;life.Bond++;Flash(1,2300);Say("做到了！又完成一件事啦。  +3 金币");}Store();
 }
 void BeginFocus(bool rest){
  if(!rest){asleep=false;if(edge!=0)Reset();}sitUntil=0;standSince=tNow;
  life.Rest=rest;life.Paused=false;life.End=DateTime.Now.AddMinutes(rest?life.Break:life.Minutes);Normal();Store();
  Say(rest?"起来伸个懒腰吧。":"我坐在这里……陪你一起专注。");
 }
 void StopFocus(){life.End=DateTime.MinValue;life.Paused=life.Rest=false;Normal();Store();}
 int LeftSeconds(){return life.Paused?life.Seconds:Math.Max(0,(int)Math.Ceiling((life.End-DateTime.Now).TotalSeconds));}
 void PauseFocus(){if(!life.Paused){life.Seconds=LeftSeconds();life.Paused=true;}else{life.End=DateTime.Now.AddSeconds(life.Seconds);life.Paused=false;}Normal();Store();}
 void Due(DateTime now){
  bool dirty=false;
  if(!life.Paused&&life.End!=DateTime.MinValue&&now>=life.End){
   if(life.Rest){life.End=DateTime.MinValue;life.Rest=false;notes.Enqueue("休息结束啦。准备好了再开始吧。");}
   else{life.Completed++;life.Coins+=10;life.Bond+=2;
    var end=life.End.AddMinutes(life.Break);
    life.Rest=now<end;life.End=life.Rest?end:DateTime.MinValue;
    notes.Enqueue(life.Rest?"专注完成！ +10 金币，休息到 "+end.ToString("HH:mm")+"。":"上轮专注和休息已结束，获得 10 金币。");
   }
   Normal();dirty=true;
  }


  if(dirty)Store();
 }
 // Pending reminders are derived from the journal until actually presented.
 Todo NextReminder(DateTime now){
  if(covered||life.Silent||down||tNow<clearAt)return null;
  Todo next=null;
  foreach(var t in life.Tasks)
   if(!t.Done&&!t.Notified&&t.Due!=DateTime.MinValue&&now>=t.Due&&(next==null||t.Due<next.Due))next=t;
  return next;
 }
 void NotifyNext(DateTime now){
  if(covered||life.Silent||down||tNow<clearAt)return;
  var todo=NextReminder(now);
  if(todo==null&&notes.Count==0)return;
  var msg=todo==null?notes.Dequeue():"别忘了……"+todo.Title;
  if(edge==0&&!hidden&&fixedPose<0)Flash(msg.StartsWith("喝")?16:8,4600);
  Say(msg,true);
  if(todo!=null){todo.Notified=true;Store();}
 }
 void Pulse(){
  var now=DateTime.Now;
  if(!down){covered=life.Full&&Fullscreen();SyncVisibility();}
  Scan();TellDone();PollAily();
  Presence();if(tNow>clearAt)HideSpeech();
  TrackUsage(now,tNow,UsingComputer);
  Due(now);
  if(now.Hour!=previousHour){
   previousHour=now.Hour;
   if(!IsFocusing&&!covered&&!hidden&&!down&&!life.Silent&&life.Talk>0&&fixedPose<0&&edge==0){
    if(now.Hour==8){Flash(8,4200);Say("早呀，今天先完成哪件小事呢？");}
    if(now.Hour==12){PlayCare(1,true);Say("午饭时间到啦，我也去接杯水。");}
    if(now.Hour==15){Flash(2,4200);Say("宗次郎也醒了，一起休息一小会儿吧。");}
    if(now.Hour==18){Flash(8,4200);Say("到傍晚了……今天也辛苦啦。");}
    if(now.Hour==23){Say("已经很晚了……我陪你收个尾吧。");}
   }
  }
  NotifyNext(now);RefreshCare(now);
  if(home!=null&&home.Visible)home.RefreshStatus();
  if(panel!=null&&panel.Visible)panel.Invalidate();
  tray.Text=life.Name+(Pending?" · Codex 有待查看结果":Working?" · Codex 思考中":life.End==DateTime.MinValue?" · 右键设置，双击找回":(life.Rest?" · 休息 ":" · 专注 ")+TimeText());
 }
 string TimeText(){int s=LeftSeconds();return (s/60).ToString("00")+":"+(s%60).ToString("00");}
}
