using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
partial class Hifumi {
 long shakeUntil=-1,strokeTime,turnTime;
 int extreme,heading,reversals;
 double sway,swayRate;
 int ShakeDistance{get{return Clip(H/5,30,74);}}
 int StandDistance{get{return Clip(H/5,24,72);}}
 void ResetShake(int x,long t){
  extreme=x;strokeTime=turnTime=t;heading=reversals=0;shakeUntil=-1;sway=swayRate=0;
 }
 void TrackShake(int x,long t){
  int delta=x-extreme;
  if(t-strokeTime>420){heading=reversals=0;extreme=x;strokeTime=t;return;}
  if(heading!=0&&delta*heading>0){extreme=x;strokeTime=t;return;}
  if(Math.Abs(delta)<ShakeDistance)return;
  if(heading==0||t-turnTime>440)reversals=0;else reversals++;
  heading=Math.Sign(delta);turnTime=strokeTime=t;extreme=x;
  if(reversals>=2)shakeUntil=t+850;
 }
 int DragPad{get{return (int)Math.Ceiling(H*.51);}}
 int DragInset{get{return (int)Math.Ceiling(H*.115);}}
 byte[] swaySource,swayTarget;
 void SwingArt(Graphics g,Bitmap sprite,int width,int height){
  int w=width-2*DragPad,h=height-2*DragInset;
  double time=(tNow-start)*.009;
  double amount=kick*(reversals>=1?1.72:1.06)+Math.Sin(time)*(.9+energy*3.6);
  int pad=(int)Math.Ceiling(h*.24),sw=w+2*pad;
  using(var layer=new Bitmap(sw,h,PixelFormat.Format32bppPArgb)){
   using(var draw=Graphics.FromImage(layer)){draw.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;draw.DrawImage(sprite,pad,0,w,h);}
   int first=(int)(h*(style==0?.721:.703)),rows=h-first;
   var bits=layer.LockBits(new Rectangle(0,first,sw,rows),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
   try{
    int stride=bits.Stride,n=rows*stride;
    if(swaySource==null||swaySource.Length<n){swaySource=new byte[n];swayTarget=new byte[n];}
    Marshal.Copy(bits.Scan0,swaySource,0,n);Array.Clear(swayTarget,0,n);
    double bend=Math.Sin(amount*Math.PI/180);
    for(int j=0;j<rows;j++){
     double u=j/(double)rows,dx=-bend*j*Ease(u*2.4),sourceY=j*(1+.28*bend*bend*u);
     int sy=(int)sourceY;if(sy>=rows)continue;
     int shift=(int)Math.Floor(dx),f=(int)((dx-shift)*256),fy=(int)((sourceY-sy)*256);
     int end=Math.Min(sw-1,pad+w+3);
     for(int x=pad-3;x<end;x++){
      int dest=x+shift;if(dest<0||dest>=sw)continue;
      int src=sy*stride+x*4,src2=sy+1<rows?src+stride:src;
      int target=j*stride+dest*4;
      for(int c=0;c<4;c++){
       int a=swaySource[src+c]*(256-f)+swaySource[src-4+c]*f;
       int b=swaySource[src2+c]*(256-f)+swaySource[src2-4+c]*f;
       swayTarget[target+c]=(byte)((a*(256-fy)+b*fy)>>16);
      }
     }
    }
    Marshal.Copy(swayTarget,0,bits.Scan0,n);
   }finally{layer.UnlockBits(bits);}
   var state=g.Save();float gripX=w/2-offsetX,gripY=h/2-offsetY;
   g.TranslateTransform(DragPad+gripX,DragInset+gripY);
   g.RotateTransform((float)sway);
   g.DrawImageUnscaled(layer,-pad-(int)gripX,-(int)gripY);
   g.Restore(state);
  }
 }
 void HoldSeat(long t,bool stand){
  landing=-500;previous=-1;
  asleep=false;standSince=t;sitUntil=0;
  if(stand){EndDrop();if(fixedPose==18)fixedPose=-1;Normal();return;}
  EndDrop();
 }
 static int ShakeTest(){
  using(var p=new Hifumi(true))using(var sheet=new Bitmap(1320,552))using(var g=Graphics.FromImage(sheet)){
   p.area=new Rectangle(0,0,2000,1500);p.simulated=p.center=new Point(900,500);g.Clear(Color.LavenderBlush);
   for(int k=0;k<2;k++)for(int size=0;size<heights.Length;size++){
    p.scale=size;p.style=k;p.edge=p.originEdge=0;p.drag=true;p.both=k==0;p.SetGrip();
    int dist=p.ShakeDistance+10;
    p.BeginSwing(900,0);for(int i=1;i<20;i++)p.StepSwing(900+i*10,i*18);
    if(p.shakeUntil>0)return 155;
    p.BeginSwing(900,0);for(int i=1;i<20;i++)p.StepSwing(900+(i%2)*6,i*18);
    if(p.shakeUntil>0)return 156;
    p.BeginSwing(900,0);
    for(int i=1;i<=18;i++){
     int x=i<=6?900+dist*i/6:i<=12?900+dist-(i-6)*dist*2/6:900-dist+(i-12)*dist*2/6;
     p.StepSwing(x,i*18);
    }
    if(p.shakeUntil<=324||Math.Abs(p.sway)<1)return 157;
    p.previewTime=324;Rectangle r;
    using(var b=p.Frame(out r)){
     if(b.GetPixel(p.Pointer.X-r.X,p.Pointer.Y-r.Y).A<50)return 158;
     if(size==2)g.DrawImage(b,125-(int)(b.Width*105.0/b.Height),276*k+32,(int)(b.Width*210.0/b.Height),210);
    }
    p.drag=false;p.ReleasePet(330,p.Pointer,p.Pointer);
    if(!p.dropped||p.life.ShakeSit||p.DropPose(330)!=19||p.DropPose(475)!=20||p.DropPose(630)!=21||p.DropPose(1010)!=22||p.DropPose(1540)!=18)return 159;
    int j=0;foreach(int dt in new[]{75,218,354,520,900,2040}){
     p.previewTime=330+dt;p.UpdateDrop(p.previewTime);p.previous=-1;
     using(var b=p.Frame(out r))if(size==2)g.DrawImage(b,251+175*j,k*276+31,175,210);
     j++;
    }
    p.previewTime=4430;p.UpdateDrop(p.tNow);if(p.riseAt!=4430||p.DisplayPose!=23)return 160;
    p.previewTime=5990;p.UpdateDrop(p.tNow);if(p.dropped||p.DisplayPose!=0)return 164;
    p.life.ShakeSit=true;p.HoldSeat(p.tNow,false);p.previewTime=120000;p.UpdateDrop(p.tNow);if(p.DisplayPose!=18)return 165;
    p.EndDrop();p.BeginSwing(900,120050);p.ReleasePet(120100,p.Pointer,new Point(930,500-p.StandDistance+1));
    if(!p.life.ShakeSit||p.riseAt>=0)return 161;
    p.EndDrop();p.BeginSwing(900,120200);p.ReleasePet(120350,p.Pointer,new Point(900,500-p.StandDistance));
    if(p.life.ShakeSit||p.dropped||p.riseAt!=-1||p.Seated||p.DisplayPose!=0)return 162;
    p.UpdateDrop(122000);if(p.dropped||p.Seated)return 163;
   }
   sheet.Save("work/shake317.png",ImageFormat.Png);
  }
  return 0;
 }
}
