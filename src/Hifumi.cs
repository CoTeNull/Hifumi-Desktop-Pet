using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

partial class Hifumi:Form {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Rectangle r);
 Rectangle Actual(){Rectangle r;GetWindowRect(Handle,out r);return Rectangle.FromLTRB(r.X,r.Y,r.Width,r.Height);}
 [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr w,IntPtr screen,ref Point at,ref Size size,IntPtr dc,ref Point src,int key,ref Blend blend,int flags);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr h);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend {public byte op,flags,alpha,format;}
 protected override CreateParams CreateParams { get {var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;} }
 protected override bool ShowWithoutActivation {get{return true;}}
 static readonly string[] names={"待机","微笑","抱宗次郎","手机聊天","害羞捂脸","偷偷看你","认真绘画","打瞌睡","挥手问好"};
 static readonly int[] heights={150,210,270,340,420};
 static readonly string cfg=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","settings.txt");
 Dictionary<int,Bitmap> cache=new Dictionary<int,Bitmap>();
 Timer tick=new Timer(); Stopwatch clock=Stopwatch.StartNew(); Random rng=new Random();
 NotifyIcon tray;
 int style=0,scale=1,pose=0,fixedPose=-1,edge=0,originEdge,offsetX,offsetY;
 bool down,drag,waitExit; double hover; long start,until,leave; Point center,press; Rectangle area;
 Point? simulated; Point Pointer {get{return simulated??Cursor.Position;}}
 int H {get{return heights[scale];}}
 static int Clip(int v,int a,int b){return Math.Max(a,Math.Min(v,b));}
 static Bitmap Read(int key){
  int action=key>=96?key-32:key;
  bool care=CareSprite(action);
  bool carried=action>=Carry&&action<=TurnAway;
  bool rising=key<64&&(key%32==23||key%32==27);
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(care?(action<=SeatSip?"sip":"stretch"):rising?"riseSocks":carried?(action==Carry?"carry":action==BlinkTurn?"blink":action==Look?"look":"turn"):key>=Daydream?"seatIdles":key%32>=AirStart?"airborne":key%32==SeatedPhone?"seatedPhone":"p"+(key%32>=11?key/32*32+(key%32<=12?11:key%32>=25?16:key%32>=19?15:key%32==18?14:key%32==17?13:12):key)))
  using(var img=new Bitmap(s)){
   int id=key>=Daydream?18:key%32; Rectangle r=new Rectangle(0,0,img.Width,img.Height);

   if(id==11||id==12)r=id==11?new Rectangle(key<20?88:85,0,725,887):new Rectangle(960,95,770,766);
   if(care){int cut=action<=SeatSip?592:550;int half=img.Width/2;r=new Rectangle(CareSeated(action)?half:0,key<96?0:cut,half,key<96?cut:img.Height-cut);}
   else if(rising){int cut=img.Height*53/100;r=new Rectangle(id==23?0:img.Width/4,key<32?0:cut,img.Width/4,key<32?cut:img.Height-cut);}
   else if(carried){int split=img.Width*48/100;r=key<96?new Rectangle(0,0,split,img.Height):new Rectangle(split,0,img.Width-split,img.Height);}
   else if(key>=Daydream){bool q=key<Daydream+32;r=new Rectangle(key%32==0?0:630,q?0:606,key%32==0?630:img.Width-630,q?606:img.Height-606);}
   else if(id>=AirStart){int cut=img.Height*45/100;r=new Rectangle((id-AirStart)*img.Width/2,key<32?0:cut,img.Width/2,key<32?cut:img.Height-cut);}
   else if(id==SeatedPhone)r=new Rectangle((key/32)*(img.Width/2),0,img.Width/2,img.Height);
   else if(id>=19){int cols=id>=25?2:3,cell=id>=25?id-25:id-19;
    int cw=img.Width/cols,ch=img.Height/2;
    r=new Rectangle(cell%cols*cw,cell/cols*ch,cw,ch);
   }
   if(id>=13&&id<17){
    int cell=(id-13)%4,cw=img.Width/2,ch=img.Height/2;
    r=new Rectangle(cell%2*cw,cell/2*ch,cw,ch);
   }
   int h=id==11||id==12?240:480;
   var b=new Bitmap((int)Math.Round(h*r.Width/(double)r.Height),h,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(img,new Rectangle(0,0,b.Width,h),r,GraphicsUnit.Pixel);}
   var bd=b.LockBits(new Rectangle(0,0,b.Width,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
   var buf=new byte[bd.Stride*h];Marshal.Copy(bd.Scan0,buf,0,buf.Length);
   for(int i=3;i<buf.Length;i+=4)if(buf[i]<24)buf[i]=0;
   Marshal.Copy(buf,0,bd.Scan0,buf.Length);b.UnlockBits(bd);
   if(id<9||id>=13){
    int left=b.Width,top=h,right=0,bottom=0;
    if(id>=13){
     for(int y=0;y<h;y++)for(int x=0;x<b.Width;x++)if(buf[y*bd.Stride+x*4+3]>140){
      left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
     }
    }else{left=0;top=0;right=b.Width-1;bottom=h-1;}
    var full=new Bitmap(400,480,PixelFormat.Format32bppArgb);
    using(var g=Graphics.FromImage(full)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     int dh=care?(CareSeated(action)?PoseHeight(key/32%2,18)+(action==SeatStretch?52:0):470):id>=18?PoseHeight(key/32%2,id):480;
     if(id>=AirStart)dh=Math.Min(dh,398*(bottom-top+1)/(right-left+1));
     int dw=Math.Min(400,(int)Math.Round((double)dh*(right-left+1)/(bottom-top+1)));
     g.DrawImage(b,new Rectangle((400-dw)/2,480-dh,dw,dh),new Rectangle(left,top,right-left+1,bottom-top+1),GraphicsUnit.Pixel);
    }b.Dispose();return full;
   }return b;
  }
 }
 Bitmap Sprite(int id){
  int key=32*style+id;Bitmap b;if(!cache.TryGetValue(key,out b))cache[key]=b=Read(key);return b;
 }
 static int Nearest(Point p,Rectangle a,int dx,int dy,int h,int from){
  int x=p.X+dx,y=p.Y+dy,w=(int)(h*.19);
  int[] d={999999,Math.Min(p.X-a.Left,x-a.Left-w),Math.Min(a.Right-p.X,a.Right-x-w),Math.Min(p.Y-a.Top,y-a.Top-h/2),Math.Min(a.Bottom-p.Y,a.Bottom-y-h/2)};
  int[] raw={0,p.X-a.Left,a.Right-p.X,p.Y-a.Top,a.Bottom-p.Y};
  int best=0;
  for(int i=1;i<=4;i++){if(from!=0)d[i]=raw[i]-(i==from?18:0);if(d[i]<=14&&d[i]<d[best])best=i;}
  return best;
 }
 void Clamp(){
  int w=(int)(H*.32); if(edge==0)center=new Point(Clip(center.X,area.Left+w,area.Right-w),Clip(center.Y,area.Top+H/2,area.Bottom-H/2));
  else{int m=(int)(H*.32);center=new Point(Clip(center.X,area.Left+m,area.Right-m),Clip(center.Y,area.Top+m,area.Bottom-m));}
 }
 void Reset(){
  EndDrop();
  edge=0;hover=0;area=Screen.FromPoint(Pointer).WorkingArea;center=new Point(area.Right-H/2-30,area.Bottom-H/2-35);Clamp();
 }
 void Save(){
  if(simulated.HasValue||settingsBlocked)return;
  try{AtomicWrite(cfg,stream=>{
   using(var writer=new StreamWriter(stream))writer.Write(string.Join(",",style,scale,edge,center.X,center.Y,area.X,area.Y,fixedPose));
  });}catch{recent="未能保存外观，请检查 Data 目录。";}
 }
 bool settingsBlocked;
 void LoadState(){
  Reset();
  var v=Recover(cfg,path=>{
   var data=Array.ConvertAll(File.ReadAllText(path).Split(','),int.Parse);
   if(data.Length<8)throw new InvalidDataException();
   return data;
  },out settingsBlocked);
  if(v!=null){
   style=Clip(v[0],0,1);scale=Clip(v[1],0,4);fixedPose=v[7]==18?18:Clip(v[7],-1,8);
   foreach(var screen in Screen.AllScreens)if(screen.WorkingArea.Location==new Point(v[5],v[6])){
    area=screen.WorkingArea;edge=Clip(v[2],0,4);center=new Point(v[3],v[4]);break;
   }
  }
  Clamp();Normal();
 }
 void Normal(){pose=IsFocusing?18:Math.Max(0,fixedPose);until=tNow+RestTime();}
 void Flash(int id,int ms){pose=id;until=clock.ElapsedMilliseconds+ms;}
 void Present(Bitmap bmp,Point at){
  IntPtr dc=CreateCompatibleDC(IntPtr.Zero),hb=bmp.GetHbitmap(Color.FromArgb(0)),old=SelectObject(dc,hb);
  var blend=new Blend{alpha=255,format=1};var size=bmp.Size;var zero=Point.Empty;
  try{if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref at,ref size,dc,ref zero,0,ref blend,2))throw new Exception("绘制失败");}
  finally{SelectObject(dc,old);DeleteObject(hb);DeleteDC(dc);}
 }
 const int Carry=66,Look=67,BlinkTurn=68,TurnAway=69;
 bool rightHold;
 long carryAt;
 double carryTilt;
 int carryX;
 void CarryMove(Point pt,long t){
  if(!drag){
   if(Math.Abs(pt.X-press.X)<=4&&Math.Abs(pt.Y-press.Y)<=4)return;
   CalmCheeks();pickupOffset=edge==0?new Point(center.X-press.X,center.Y-press.Y):Point.Empty;
   HideSpeech();CancelTap();carryAt=t;carryX=pt.X;carryTilt=0;
   edge=0;drag=true;tick.Interval=18;
  }
  double target=Math.Max(-2.2,Math.Min(2.2,(carryX-pt.X)*.085));
  carryTilt+=(target-carryTilt)*.18;carryX=pt.X;
  PaintPet();
 }
 void EndCarry(bool cancel){
  bool moved=drag;
  rightHold=down=drag=false;Capture=false;
  if(!moved){tick.Interval=edge==0?55:22;if(!cancel)Options();return;}
  long elapsed=Math.Max(0,tNow-carryAt);
  if(sitUntil>carryAt)sitUntil+=elapsed;
  if(until>carryAt)until+=elapsed;
  if(idleEnd>carryAt)idleEnd+=elapsed;
  if(idleNext>carryAt)idleNext+=elapsed;
  standSince+=elapsed;
  if(cancel)edge=originEdge;
  else{
   Point pt=Pointer;area=Screen.FromPoint(pt).WorkingArea;
   edge=0;hover=0;life.ShakeSit=true;HoldSeat(tNow,false);Store();
   center=new Point(pt.X,pt.Y-H/7);
  }
  Clamp();if(!cancel)Save();
  if(!cancel){
   Rectangle bounds;
   using(var last=CarryFrame(out bounds)){
    if(shown!=null)shown.Dispose();
    shown=new Bitmap(last.Width,last.Height,PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(shown))g.DrawImageUnscaled(last,bounds.X-center.X+last.Width/2,bounds.Y-center.Y+H/2);
   }
   previous=Carry+32*style;
  }else previous=-1;
  tick.Interval=20;PaintPet();
 }
 void MovePet(){
  if((hidden||covered)&&!down){tick.Interval=200;return;}
  Point p=Pointer;long t=clock.ElapsedMilliseconds;
  if(down){
   if(rightHold){CarryMove(p,tNow);return;}
   if(!drag&&(Math.Abs(p.X-press.X)>4||Math.Abs(p.Y-press.Y)>4)){
    EndDrop();ResetSeatIdle();HideSpeech();drag=true;start=t;BeginSwing(press.X,t-16);originEdge=edge;
    both=rng.Next(2)==1;SetGrip();edge=0;hover=0;previous=-1;tick.Interval=18;
   }
   if(drag){TracePointer(p,t);StepSwing(p.X,t);PaintPet();}return;
  }
  if(edge!=0&&(EdgeCare||CareSprite(previous-style*32))){
   if(!EdgeCare)previous=-1;
   tick.Interval=33;PaintPet();return;
  }
  if(panel!=null&&panel.Visible&&edge!=0)return;
  if(edge!=0){
   Rectangle hit=Actual();hit.Inflate(4,4);bool over=hit.Contains(p);
   if(!over)waitExit=false;if(over&&!waitExit)leave=t+210;
   double old=hover;hover=Math.Max(0,Math.Min(1,hover+((!waitExit&&t<leave)?.14:-.10)));
   float before=glance;
   double phase=(t%4850)/1000.0;
   float aim=hover>0?0:(phase<1.5?0:phase<2.25?-1:phase<3.25?1:0);
   glance+=Math.Max(-.32f,Math.Min(.32f,aim-glance));
   tick.Interval=hover>0&&hover<1?22:55;if(old!=hover||before!=glance||Working)PaintPet();return;
  }
  UpdateDrop(t);if(asleep)Presence();
  ProbeEditor(p,t);Live(t);
  Animate(t);
 }
 protected override void OnMouseDown(MouseEventArgs e){

  if(down)return;
  if(e.Button==MouseButtons.Right){rightHold=true;originEdge=edge;down=true;press=Pointer;Capture=true;tick.Interval=20;return;}
  if(e.Button!=MouseButtons.Left)return;
  originEdge=edge;down=true;press=Pointer;samples=0;TracePointer(press,tNow);Capture=true;tick.Interval=20;
 }
 protected override void OnMouseMove(MouseEventArgs e){if(down)MovePet();}
 protected override void OnMouseUp(MouseEventArgs e){
  if(rightHold){if(e.Button==MouseButtons.Right){MovePet();EndCarry(false);}return;}
  if(!down||e.Button!=MouseButtons.Left)return;
  MovePet();down=false;Capture=false;Point p=Pointer;
  if(drag){
   drag=false;area=Screen.FromPoint(p).WorkingArea;
   edge=Nearest(p,area,0,0,H,originEdge==0?-1:originEdge);if(edge==0&&area.Bottom-p.Y<H*.18)edge=4;
   center=edge==0?new Point(p.X+offsetX,p.Y+offsetY):p;Clamp();
   ReleasePet(tNow,press,p);waitExit=edge!=0;hover=edge==0?0:1;leave=0;Normal();Save();
  }else if(Pending||unread>0){CancelTap();OpenResult();}else if(edge==0){PetClick();}else if(ClickCodex){OpenCodex();}else if(edge!=0){hover=1;waitExit=false;leave=clock.ElapsedMilliseconds+600;}
  else Tap();
  tick.Interval=dropped?16:edge==0?55:22;PaintPet();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(down&&!Capture){if(rightHold){EndCarry(true);return;}drag=false;down=false;edge=originEdge;Clamp();PaintPet();}}
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 Icon TrayFace(){using(var iconBmp=new Bitmap(Sprite(12),32,32)){var h=iconBmp.GetHicon();try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}}}
 Hifumi(bool test=false){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;Size=new Size(1,1);
  if(test)return;LoadState();LoadLife();Location=center;Setup();tick.Interval=55;tick.Tick+=(s,e)=>MovePet();
  Shown+=(s,e)=>{StartLife();PaintPet();tick.Start();};
  FormClosed+=(s,e)=>{tick.Stop();CancelTap();StopLife();Save();tray.Visible=false;tray.Dispose();if(panel!=null)panel.Dispose();foreach(var b in cache.Values)b.Dispose();};
 }
 [STAThread]static int Main(string[] args){
  // Use TLS 1.2 instead of legacy .NET Framework SSL3/TLS 1.0 defaults.
  System.Net.ServicePointManager.SecurityProtocol=(System.Net.SecurityProtocolType)3072;
  SetProcessDPIAware();if(args.Length>0&&args[0]=="--usage-test")return UsageTest();
  if(args.Length>0&&args[0]=="--care-test")return CareTest();if(args.Length>0&&args[0]=="--upgrade-test")return UpgradeTest();
  if(args.Length>0&&args[0]=="--throw-test")return ThrowTest();if(args.Length>0&&args[0]=="--shake-test")return ShakeTest();if(args.Length>0&&args[0]=="--refresh-test")return RefreshTest();if(args.Length>0&&args[0]=="--bot-test")return BotTest();if(args.Length>0&&args[0]=="--fall-test")return FallTest();if(args.Length>0&&args[0]=="--aily-test")return AilyTest();if(args.Length>0&&args[0]=="--input-test")return InputTest();if(args.Length>0&&args[0]=="--link-test")return LinkTest();if(args.Length>0&&args[0]=="--auto-test")return AutoTest();if(args.Length>0&&args[0]=="--life-test")return LifeTest();
  if(args.Length>0&&args[0]=="--test"){
   for(int i=0;i<2;i++)for(int j=0;j<=AirBrace;j++)using(var b=Read(32*i+j)){if(b.Width<100||b.GetPixel(0,0).A>100)return 4;}
   var a=new Rectangle(-1920,0,1920,1040);Point[] p={new Point(-500,500),new Point(-1918,500),new Point(-2,500),new Point(-500,2),new Point(-500,1039)};
   for(int i=0;i<5;i++)if(Nearest(p[i],a,0,0,210,0)!=i||Nearest(p[0],a,0,70,210,i)!=0)return 5;return 0;
  }
  if(args.Length>0&&args[0]=="--render-test"){
   using(var app=new Hifumi(true)){
     app.area=new Rectangle(-8000,-8000,1920,1040);app.center=new Point(-7200,-7500);app.Location=app.center;
     for(app.style=0;app.style<2;app.style++){
       app.edge=0;for(app.pose=0;app.pose<9;app.pose++)app.PaintPet();
       app.pose=0;
       for(app.edge=1;app.edge<=4;app.edge++){
         app.hover=0;app.PaintPet();var small=app.Actual();app.hover=1;app.PaintPet();
         if(app.Actual().Height<=small.Height&&app.Actual().Width<=small.Width)return 6;
       }
       app.edge=0;app.drag=true;app.offsetX=-9000;app.offsetY=-9000;
       app.PaintPet();app.both=true;app.SetGrip();app.start-=185;app.PaintPet();app.drag=false;
     }
   }return 0;
  }
  if(args.Length>0&&args[0]=="--motion-test"){
   using(var app=new Hifumi(true)){
    var a=Screen.PrimaryScreen.WorkingArea;app.area=a;
    var m=new Point(a.Left+a.Width/2,a.Top+a.Height/2);
    app.center=m;app.simulated=m;app.PaintPet();
    var ev=new MouseEventArgs(MouseButtons.Left,1,0,0,0);
    var right=new MouseEventArgs(MouseButtons.Right,1,0,0,0);
    using(var sheet=new Bitmap(1250,600))using(var g=Graphics.FromImage(sheet)){
     g.Clear(Color.LavenderBlush);
     for(int k=0;k<2;k++)for(int mode=0;mode<5;mode++){
      app.style=k;app.scale=2;app.center=m;app.simulated=m;app.fixedPose=mode==1?18:-1;
      app.life.ShakeSit=mode==2;app.sitUntil=mode==3?app.tNow+6000:0;
      if(mode==2)app.HoldSeat(app.tNow,false);else if(mode==4)app.StartDrop(app.tNow);else app.EndDrop();
      app.Normal();if(mode==0&&app.DisplayPose!=0)return 204;
      app.OnMouseDown(right);app.MovePet();if(app.drag)return 201;
      foreach(int delta in new[]{125,-135,165,-150,90}){app.simulated=new Point(m.X+delta,m.Y);app.MovePet();}
      if(!app.rightHold||!app.drag)return 202;
      if(mode==0){
       long old=app.previewTime;int col=0;
       foreach(int ms in new[]{380,1290,1490,1900,2850}){
        app.previewTime=app.carryAt+ms;Rectangle rr;
        using(var f=app.Frame(out rr))g.DrawImageUnscaled(f,12+col*250,15+k*300);
        col++;
       }
       app.previewTime=old;
       if(CarryGaze(1900)!=0||CarryGaze(2850)!=1||CarryGaze(3700)!=0||CarryStage(1290)!=Carry||CarryStage(1490)!=BlinkTurn||CarryStage(1900)!=TurnAway)return 208;
       if(BlushAmount(450)!=0||BlushAmount(850)!=.5||BlushAmount(1250)!=1||SamePixels(app.CalmCheeks(),app.Sprite(Carry))||SamePixels(app.PeekEyes(),app.Sprite(TurnAway)))return 207;
      }
      app.OnMouseUp(right);Point released=app.center;
      app.UpdateDrop(app.tNow+60000);
      if(app.down||app.drag||app.rightHold||app.thrown||app.dropped||!app.life.ShakeSit||app.DisplayPose!=18||released.X!=m.X+90)return 203;
     }
     sheet.Save("work/carry333.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    app.life.ShakeSit=false;app.style=0;app.fixedPose=-1;app.sitUntil=0;app.Normal();
    Point[] sides={m,new Point(a.Left+3,m.Y),new Point(a.Right-3,m.Y),new Point(m.X,a.Top+3),new Point(m.X,a.Bottom-3)};
    for(int i=1;i<=4;i++){
     app.center=m;app.simulated=m;app.OnMouseDown(ev);app.simulated=sides[i];app.MovePet();
     if(!app.drag)return 10+i;
     app.OnMouseUp(ev);if(app.edge!=i||app.drag||app.dropped)return 20+i;
     app.simulated=m;for(int k=0;k<12;k++)app.MovePet();
     if(app.hover!=0)return 30+i;
     var rect=app.Actual();app.simulated=new Point(rect.Left+rect.Width/2,rect.Top+rect.Height/2);
     for(int k=0;k<10;k++)app.MovePet();
     if(app.hover<.99)return 40+i;
     app.OnMouseDown(ev);app.simulated=m;app.MovePet();if(!app.drag)return 50+i;
     app.OnMouseUp(ev);if(app.edge!=0||app.drag||app.dropped)return 60+i;
    }
    app.scale=1;
    foreach(int dy in new[]{0,12,app.H/2,app.H}){
     app.edge=0;app.center=m;app.simulated=m;app.OnMouseDown(ev);
     app.simulated=new Point(m.X+45,m.Y-app.H-20);app.MovePet();
     app.simulated=new Point(m.X+75,m.Y-dy);app.OnMouseUp(ev);
     if(app.dropped||app.life.ShakeSit)return 108;
    }
   }return 0;
  }
  if(args.Length>0&&args[0]=="--preview"){
   using(var app=new Hifumi(true)){
    app.area=new Rectangle(0,0,1600,1000);app.center=new Point(800,500);app.scale=2;
    using(var panel=new Settings(app))using(var ui=new Bitmap(panel.Width,panel.Height)){panel.DrawToBitmap(ui,panel.ClientRectangle);ui.Save("work/panel.png",ImageFormat.Png);}
    using(var img=new Bitmap(900,480))using(var g=Graphics.FromImage(img)){
     g.Clear(Color.FromArgb(240,232,238));
     for(int i=0;i<2;i++){
      app.style=i;app.drag=false;app.simulated=app.center;
      for(int j=0;j<6;j++){
       app.edge=j<3?1:4;app.hover=j%3==2?1:0;app.glance=j%3==1?1:0;
       Rectangle rr;using(var b=app.Frame(out rr)){g.DrawImageUnscaled(b,22+(j%3)*146+440*i, j<3?12:236-b.Height);}
      }
      app.edge=0;app.drag=true;app.both=i==1;app.SetGrip();app.start=app.clock.ElapsedMilliseconds;
      Rectangle r;using(var b=app.Frame(out r)){g.DrawImage(b,440*i+150,244,139,226);}
     }img.Save("work/check.png",ImageFormat.Png);
    }
   }return 0;
  }
    if(args.Length>0&&args[0]=="--anchor-test"){
   using(var a=new Hifumi(true)){
    a.area=new Rectangle(0,0,1600,1000);a.center=new Point(800,500);a.simulated=a.center;
    for(a.style=0;a.style<=1;a.style++)for(a.scale=0;a.scale<5;a.scale++){
     a.drag=true;a.edge=0;
     for(int i=0;i<2;i++){
      a.both=i==1;a.SetGrip();a.start=a.tNow;
      Rectangle r,r2;
      using(var b=a.Frame(out r)){
       int x=800-r.X,y=500-r.Y;
       if(b.GetPixel(x,y).A<65)return 10+10*a.style+2*a.scale+i;
       a.start-=230;
       using(var c=a.Frame(out r2)){
        if(r!=r2)return 33;
        for(int yy=0;yy<b.Height*.66;yy+=4)for(int xx=0;xx<b.Width;xx+=4)if(b.GetPixel(xx,yy)!=c.GetPixel(xx,yy))return 34;
       }
      }
     }
     a.drag=false;
     for(a.edge=1;a.edge<=4;a.edge++){
      a.hover=0;a.glance=-1;Rectangle r1,r2;using(var b=a.Frame(out r1)){
       a.glance=1;using(var c=a.Frame(out r2)){
        if(r1!=r2)return 35;
        int changes=0;for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++)if(b.GetPixel(x,y)!=c.GetPixel(x,y))changes++;
        if(changes==0)return 100+a.style*50+a.scale*5+a.edge;
       }
      }
     }
     a.edge=0;
     for(a.pose=0;a.pose<9;a.pose++){
      using(var b=new Bitmap(a.H,a.H))using(var c=new Bitmap(a.H,a.H)){
       using(var g=Graphics.FromImage(b))a.Breathe(g,a.Sprite(a.pose),a.H,a.H,0);
       using(var g=Graphics.FromImage(c))a.Breathe(g,a.Sprite(a.pose),a.H,a.H,2050);
       for(int x=0;x<a.H;x+=3)for(int y=a.H*8/10;y<a.H;y+=3)if(b.GetPixel(x,y)!=c.GetPixel(x,y))return 37;
      }
     }
    }
   }return 0;
  }
 if(args.Length>0&&args[0]=="--seam-test"){
  using(var a=new Hifumi(true))using(var sheet=new Bitmap(1000,570))using(var p=Graphics.FromImage(sheet)){
   p.Clear(Color.FromArgb(228,238,249));a.simulated=new Point(500,400);
   for(a.style=0;a.style<2;a.style++){
    for(a.scale=0;a.scale<5;a.scale++)for(a.pose=0;a.pose<9;a.pose++){
     int h=a.H,w=(int)(h*.616);
     using(var b=new Bitmap(w,h)){
      foreach(int t in new int[]{0,1050,2050,4100,4190}){
       a.landing=4100;
       using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);a.Breathe(g,a.Sprite(a.pose),w,h,t);}
       for(int y=h/8;y<h*6/10;y++){
        bool found=false;
        for(int x=w*4/10;x<w*7/10;x+=2)if(b.GetPixel(x,y).A>160){found=true;break;}
        if(!found)return 70+a.pose;
       }
       if(a.scale==2&&a.pose==0&&(t==2050||t==4190))p.DrawImageUnscaled(b,t==2050?15:205,8+a.style*280);
      }
     }
    }
    a.scale=2;a.drag=true;a.both=a.style==1;a.SetGrip();a.start=a.tNow;
    a.BeginSwing(0,0);
    for(int n=0;n<3;n++){
     if(n==1)for(int j=1;j<=10;j++)a.StepSwing(36*j,j*16);
     if(n==2)for(int j=1;j<=10;j++)a.StepSwing(360-36*j,160+j*16);
     if(n==1&&a.kick<15||n==2&&a.kick>-15)return 85;
     Rectangle r;using(var frame=a.Frame(out r))p.DrawImageUnscaled(frame,413+190*n,8+a.style*280);
    }
    for(int j=1;j<=55;j++)a.StepSwing(0,320+j*16);
    if(Math.Abs(a.kick)>.1)return 86;
    a.drag=false;
   }
   sheet.Save("work/seams.png",ImageFormat.Png);
  }return 0;
 }
bool first;using(var mutex=new Mutex(true,"HifumiDesktopV1",out first)){if(!first){MessageBox.Show("日富美已经在运行了。请从托盘退出旧版，再打开新版。","日富美");return 0;}Application.EnableVisualStyles();var livePet=new Hifumi();if(args.Length>0&&args[0]=="--chat")livePet.Shown+=(s,e)=>livePet.BeginInvoke(new Action(delegate{livePet.OpenAily();if(livePet.agent.SignedIn&&livePet.agent.questionId!="")livePet.StartBot(false,null);}));if(args.Length>0&&args[0]=="--feishu")livePet.Shown+=(s,e)=>livePet.BeginInvoke(new Action(delegate{livePet.OpenAily();livePet.ConfigView();}));if(args.Length>0&&args[0]=="--login")livePet.Shown+=(s,e)=>livePet.BeginInvoke(new Action(delegate{livePet.OpenAily(false);if(livePet.agent.HasApp&&!livePet.agent.Ready&&!livePet.agent.Renewable)livePet.StartBot(true,null);else if(livePet.agent.SignedIn&&livePet.agent.questionId!="")livePet.StartBot(false,null);}));Application.Run(livePet);}return 0;
 }
}
