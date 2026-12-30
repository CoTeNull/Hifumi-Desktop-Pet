using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
partial class Hifumi {
 // Shared 480 px baseline. The two bodies have different head/body ratios.
 static readonly int[][] poseHeights={
  new[]{381,426,381,337,365,345,400,380,379,351,373,381,338,338},
  new[]{325,448,362,275,309,297,390,320,325,311,345,320,287,287}
 };
 static int PoseHeight(int skin,int id){return poseHeights[skin][id-18];}
 bool dropped;
 bool[] warmed=new bool[2];
 void WarmDrop(){
  int skin=style;if(warmed[skin]||!IsHandleCreated)return;warmed[skin]=true;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   for(int id=19;id<=AirBrace;id++){
    int key=skin*32+id;Bitmap image=Read(key);
    try{BeginInvoke((Action)delegate{if(IsDisposed||cache.ContainsKey(key))image.Dispose();else cache[key]=image;});}
    catch(InvalidOperationException){image.Dispose();return;}
   }
  });
 }
 long dropAt,riseAt=-1;
 bool Seated{get{return life.ShakeSit||IsFocusing||fixedPose==18||tNow<sitUntil;}}
 const int SeatedPhone=29;
 // Pick the activity first. Register future seated variants here so a task never forces a stand-up.
 static int WhileSeated(int action){
  switch(action){
   case 3:return SeatedPhone;
   case 17:return 25;
   case 6:return 26;
   default:return 18;
  }
 }
 static bool IsSeatFrame(int id){return CareSeated(id)||id==18||id==25||id==26||id==SeatedPhone||id==Daydream||id==PlaySojiro;}
 int SeatPose{get{int current=WhileSeated(ActivityPose);return current==18&&tNow<idleEnd?seatIdle:current;}}
 void EndDrop(){thrown=false;dropped=false;riseAt=-1;}
 void ReleasePet(long t,Point from,Point to){
  bool shaken=t<=shakeUntil&&originEdge==0&&edge==0;shakeUntil=-1;
  if(!shaken&&TryThrow(t))return;
  samples=0;
  if(shaken){
   StartDrop(t);Store();return;
  }
  if(life.ShakeSit){
   if(edge==0){bool up=originEdge==0&&from.Y-to.Y>=StandDistance;life.ShakeSit=!up;HoldSeat(t,up);Store();}
   else EndDrop();
   return;
  }
  EndDrop();asleep=false;standSince=t;landing=-500;previous=-1;
 }
 void StartDrop(long t){
  EndDrop();asleep=false;standSince=t;sitUntil=0;
  if(edge!=0)return;
  life.ShakeSit=false;dropped=true;dropAt=t;previous=-1;landing=-500;
  int margin=(int)Math.Ceiling(H*.409);
  center.X=Clip(center.X,area.Left+margin,area.Right-margin);
 }
 void UpdateDrop(long t){
  if(!dropped)return;
  if(edge!=0||drag){EndDrop();return;}
  if(riseAt<0&&t-dropAt>=4100&&!Seated)riseAt=t;
  if(riseAt>=0&&t-riseAt>=1560){
   EndDrop();standSince=t;Normal();until=t+6500;hoverAt=-1;nearAgain=t+4500;
  }
 }
 int DropPose(long t){
  long age=t-dropAt;
  if(age<145)return 19;
  if(age<300)return 20;
  if(age<680)return 21;
  if(age<1210)return 22;
  if(riseAt<0)return age<1700?18:SeatPose;
  long up=t-riseAt;
  return up<310?23:up<820?27:up<1210?28:24;
 }
 int DropFade(int id){
  // Poses 27 and 28 contain the shoes. Hand off on the exact frame boundary.
  if(id==27||id==28||id==24)return 0;
  if(id==19||id==20||id==21)return 48;
  if(id==22||id==23)return 85;
  return IsSeatFrame(id)?160:110;
 }
 void DropFrame(Graphics g,Bitmap image,int w,int h,long t,int id){
  double u=t-dropAt,lift=0;
  if(id==19)lift=.052*(1-Math.Pow(Math.Max(0,u)/145,2));
  if(id==20)lift=.026*(1-Ease((u-145)/155));
  if(thrown&&id==21){double a=Math.Max(0,(u-300)/380);double squash=.085*Math.Sin(a*2*Math.PI)*Math.Exp(-a*2.7);var state=g.Save();g.TranslateTransform(w*.5f,h);g.ScaleTransform((float)(1+squash*.3),(float)(1-squash));g.TranslateTransform(-w*.5f,-h);g.DrawImage(image,0,(float)(-.024*h*Math.Sin(Math.PI*a)),w,h);g.Restore(state);return;}
  if(id==21){double f=Math.Min(1,(u-300)/310);lift=.024*Math.Abs(Math.Sin(f*2*Math.PI))*(1-f);}
  if(id==24)lift=.013*Ease((t-riseAt-1210)/350);
  g.DrawImage(image,0,-(float)(h*lift),w,h);
 }
 static void Slipper(Graphics g,float x,float y,float length,float angle,int sign){
  var saved=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform(sign*length/40,length/40);
  using(var path=new GraphicsPath())using(var ink=new Pen(Color.FromArgb(73,46,65),1.55f))
  using(var shell=new SolidBrush(Color.FromArgb(255,246,239)))using(var bow=new SolidBrush(Color.FromArgb(245,159,178)))
  using(var toe=new SolidBrush(Color.FromArgb(68,53,67))){
   path.AddBezier(-19,4,-21,-15,-16,-5,-6,-5);path.AddBezier(-6,-5,4,-5,1,-13,14,-6);
   path.AddBezier(14,-6,23,-2,21,7,14,8);path.AddBezier(14,8,2,10,-17,9,-19,4);
   g.FillPath(shell,path);g.DrawPath(ink,path);g.FillEllipse(toe,9,-3,10,9);g.DrawLine(ink,-16,5,15,6);
   foreach(int d in new[]{-1,1}){var r=new Rectangle(2+d*4,-12,7,7);g.FillEllipse(bow,r);g.DrawEllipse(ink,r);}
   g.FillEllipse(bow,3,-10,5,5);
  }
  g.Restore(saved);
 }
 static bool LooseShoe(int side,long up){return up<(side<0?310:820);}
 static double ShoeTarget(int skin,int side){
  // In 23 both feet point forward. In 27 only the far
  // (screen right) foot is still in a sock. Never cross the already shod foot.
  return side<0?(skin==0?.666:.691):(skin==0?.807:.768);
 }
 // Both throws and shakes reach the seated pose at drop age 1210 ms.
 const int ShoeFadeAt=1450,ShoeStagger=105,ShoeFadeMs=460;
 const int ShoesGone=ShoeFadeAt+ShoeStagger+ShoeFadeMs;
 static double ShoeFade(long age,int side){
  return Ease((age-ShoeFadeAt-(side>0?ShoeStagger:0))/(double)ShoeFadeMs);
 }
 static void SettleShoe(Graphics g,float x,float y,float length,float angle,int facing,double fade){
  if(fade<=0){Slipper(g,x,y,length,angle,facing);return;}
  if(fade>=1)return;
  // Fade the whole slipper as one layer so its outlines never show through the bow.
  int pad=(int)Math.Ceiling(length*.72)+2;
  using(var layer=new Bitmap(pad*2,pad*2,PixelFormat.Format32bppPArgb))
  using(var attr=new ImageAttributes()){
   float size=length*(1-.32f*(float)fade);
   using(var brush=Graphics.FromImage(layer)){
    brush.SmoothingMode=SmoothingMode.AntiAlias;
    Slipper(brush,pad+x-(int)x,pad+y-(int)y+(length-size)*.24f,size,angle,facing);
   }
   attr.SetColorMatrix(new ColorMatrix{Matrix33=1-(float)fade});
   g.DrawImage(layer,new Rectangle((int)x-pad,(int)y-pad,pad*2,pad*2),0,0,pad*2,pad*2,GraphicsUnit.Pixel,attr);
  }
 }
 void DrawShoes(Graphics g,int w,int h,long t,int framePose){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  long age=t-dropAt,up=riseAt<0?-1:t-riseAt;
  foreach(int d in new[]{-1,1}){
   double flight=thrown?2:(age-156-(d<0?0:42))/345.0;
   if(flight<0)continue;
   double f=Math.Min(1,flight),dx=Ease(f),y=.967-.027*4*f*(1-f);
   if(flight>1&&flight<1.5)y-=.009*Math.Sin((flight-1)*2*Math.PI);
   double x=.5+d*(.058+(RestShoeX-.058)*dx);
   if(up>=0)x=d<0?ShoeTarget(style,d)-.095:.89;
   int facing=d;
   double angle=d*(-16+19*dx+3*Ease((flight-1)*2));
   if(framePose==24||framePose==28||framePose==27&&d<0)continue;
   double reach=d<0?(up-40)/270.0:(up-485)/335.0;
   reach=Math.Min(1,reach);
   if(reach>0){
    double target=ShoeTarget(style,d);
    x+=(target-x)*Ease(reach);y-=.018*Math.Sin(Math.PI*reach);
    angle+=d*14*Math.Sin(Math.PI*reach);
    if(d<0&&reach>.35){facing=1;angle=18*(1-reach);}
    if(d>0)y+=.018*Ease(reach);
   }
   SettleShoe(g,(float)(x*w),(float)(y*h),h*(style==0?.083f:.074f),(float)angle,facing,up<0?ShoeFade(age,d):1-Ease((up-(d<0?0:200))/180.0));
  }
 }
 static int ReleaseTest(){
  using(var p=new Hifumi(true)){
   p.area=new Rectangle(0,0,1920,1080);p.center=new Point(850,500);
   Point start=new Point(700,600);
   for(int skin=0;skin<2;skin++)for(int size=0;size<heights.Length;size++){
    p.style=skin;p.scale=size;int limit=p.H;
    foreach(int lift in new[]{-300,0,limit-1,limit,limit+10}){
     p.originEdge=p.edge=0;p.ReleasePet(500,start,new Point(1050,600-lift));
     if(p.dropped||p.life.ShakeSit)return 101;
    }
    p.originEdge=4;p.ReleasePet(500,start,new Point(700,200));if(p.dropped)return 102;
    p.originEdge=0;p.edge=1;p.ReleasePet(500,start,new Point(0,200));if(p.dropped)return 103;
    for(int t=0;t<=1300;t++){
     int shoes=(LooseShoe(-1,t)?1:0)+(LooseShoe(1,t)?1:0)+(t>=820?2:t>=310?1:0);
     if(shoes!=2||ShoeTarget(skin,-1)>=ShoeTarget(skin,1)||t>=310&&LooseShoe(-1,t)||ShoeTarget(skin,1)<=.70)return 104;
    }
   }
  }
  return 0;
 }
 static int ShoeFadeTest(){
  using(var p=new Hifumi(true))using(var chart=new Bitmap(880,224))using(var view=Graphics.FromImage(chart)){
   view.Clear(Color.LavenderBlush);
   p.life.ShakeSit=false;p.dropAt=0;
   for(int skin=0;skin<2;skin++)for(int mode=0;mode<2;mode++){
    p.style=skin;p.thrown=mode==1;
    int last=int.MaxValue,col=0;
    foreach(int age in new[]{1400,1650,1820,ShoesGone,4200}){
     using(var b=new Bitmap(220,264))using(var g=Graphics.FromImage(b)){
      p.DrawShoes(g,220,264,age,18);
      int alpha=0;
      for(int y=230;y<264;y++)for(int x=0;x<220;x++)alpha+=b.GetPixel(x,y).A;
      if((age>=ShoesGone)!=(alpha==0)||alpha>last||age<ShoesGone&&alpha==last)return 190;
      last=alpha;
      if(mode==0&&col<4){
       var clip=new Rectangle(col*220,skin*112,220,112);
       view.SetClip(clip);view.DrawImage(p.Sprite(18),clip.X,clip.Bottom-264,220,264);
       view.DrawImageUnscaled(b,clip.X,clip.Bottom-264);view.ResetClip();
      }
      col++;
     }
    }
   }
   chart.Save("work/shoe-fade.png",ImageFormat.Png);
  }
  return 0;
 }
 static int FallTest(){
  int check=ShoeFadeTest();if(check!=0)return check;check=ReleaseTest();if(check!=0)return check;
  using(var p=new Hifumi(true))using(var contact=new Bitmap(1260,880))using(var gg=Graphics.FromImage(contact)){
   gg.Clear(Color.LavenderBlush);p.area=new Rectangle(0,0,1920,1080);p.center=new Point(800,600);p.scale=3;
   int[] moments={160,300,320,490,720,800,820,1000};
   for(int k=0;k<2;k++){
    p.style=k;p.StartDrop(0);p.riseAt=4100;
    for(int i=0;i<moments.Length;i++){
     p.previewTime=p.riseAt+moments[i];p.previous=-1;Rectangle r;
     using(var frame=p.Frame(out r)){gg.SetClip(new Rectangle(i%4*315,(k*2+i/4)*220,315,220));gg.DrawImageUnscaled(frame,(i%4)*315+15,(k*2+i/4)*220-123);gg.ResetClip();}
    }
   }
   contact.Save("work/feet31.png",ImageFormat.Png);
  }
  using(var pet=new Hifumi(true))using(var sheet=new Bitmap(1080,736))using(var g=Graphics.FromImage(sheet)){
   g.Clear(Color.LavenderBlush);
   pet.center=new Point(640,500);pet.area=new Rectangle(0,0,1280,960);pet.simulated=Point.Empty;pet.scale=1;
   var html=new StringBuilder("<!doctype html><meta charset=utf-8><title>日富美 · 跌坐与起身</title><style>body{margin:0;background:#fff5f7;color:#623b55;font:16px system-ui;text-align:center}main{padding:8vh 0}img{width:min(44vw,330px)}button{background:#90385a;border:none;color:white;padding:12px 25px;border-radius:20px;cursor:pointer}h2{font-size:21px}</style><main><h2>日富美 · 跌坐与起身</h2><img id=q><img id=a><p id=s></p><button onclick='start=performance.now();paused=false'>重新播放</button> <button onclick='paused=!paused;start=performance.now()-n*40'>暂停 / 继续</button></main><script>const frames=[");
   int[] samples={80,240,480,980,1800,2460,3040,4340,4790,5180,5530,6000};
   for(int k=0;k<2;k++){
    pet.style=k;pet.scale=1;pet.edge=0;pet.previewTime=0;pet.previous=-1;pet.StartDrop(0);pet.Normal();pet.jobs=0;pet.typingUntil=pet.motionUntil=0;
    html.Append("[");
    int j=0;
    for(int time=0;time<=6400;time+=20){
     pet.previewTime=time;pet.UpdateDrop(time);
     if(time==2040)pet.KeyboardActivity();
     if(time>=2040&&time<2660)pet.motionUntil=time+220;
     if(time==2660){pet.typingUntil=0;pet.motionUntil=0;}
     pet.jobs=time>=2840&&time<3550?1:0;
     Rectangle r;using(var b=pet.Frame(out r)){
      if(time==0&&pet.DisplayPose!=19||time==400&&pet.DisplayPose!=21||time==1800&&pet.DisplayPose!=18||time==2300&&pet.DisplayPose!=25||time==3040&&pet.DisplayPose!=26||time==4640&&pet.DisplayPose!=27||time==5100&&pet.DisplayPose!=28||time==6000&&pet.DisplayPose!=0)return 93;
      if(j<samples.Length&&time>=samples[j]){
       g.DrawImage(b,j%6*180+15,(k*2+j/6)*184+2,150,180);j++;
      }
      if(time%40==0)using(var mem=new MemoryStream()){b.Save(mem,ImageFormat.Png);html.Append("'data:image/png;base64,"+Convert.ToBase64String(mem.ToArray())+"',");}
     }
    }
    html.Append("],");
   }
   html.Append("];let n=0,start=performance.now(),paused=false;const el=id=>document.getElementById(id);function tick(){if(!paused){let t=(performance.now()-start)%6800;n=Math.min(160,Math.floor(t/40));el('q').src=frames[0][n];el('a').src=frames[1][n];el('s').textContent=t<680?'哎呀……':t<2040?'坐一会儿':t<2660?'坐着打字':t<3550?'Codex 思考中':t<4100?'准备起身':t<5310?'穿好鞋子':t<5700?'站起来':'恢复陪伴'}requestAnimationFrame(tick)}tick()</script>");
   File.WriteAllText("work/drop31.html",html.ToString(),Encoding.UTF8);
   sheet.Save("work/drop31.png",ImageFormat.Png);
   pet.edge=2;pet.StartDrop(0);if(pet.dropped)return 94;
   pet.edge=0;pet.fixedPose=18;pet.StartDrop(0);pet.UpdateDrop(7000);if(!pet.dropped||pet.riseAt>=0)return 95;
   pet.EndDrop();if(pet.dropped)return 96;
  }return 0;
 }
}
