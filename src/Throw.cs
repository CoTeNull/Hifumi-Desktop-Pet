using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
partial class Hifumi {
 const int AirStart=30,AirBrace=31;
 readonly Point[] trail=new Point[32];
 readonly long[] times=new long[32];
 int samples;
 long launchTime;
 int flightMs,flightDir;
 Point launch;
 double arc;
 bool thrown;
 void TracePointer(Point p,long t){
  if(samples>0&&t-times[samples-1]<5){trail[samples-1]=p;return;}
  if(samples==trail.Length){Array.Copy(trail,1,trail,0,--samples);Array.Copy(times,1,times,0,samples);}
  trail[samples]=p;times[samples++]=t;
 }
 bool TryThrow(long t){
  int last=samples-1;samples=0;
  if(edge!=0||originEdge!=0||last<2||t-times[last]>45)return false;
  int first=last;
  while(first>0&&t-times[first-1]<=110)first--;
  long dt=t-times[first];if(dt<24||last-first<2)return false;
  double dx=trail[last].X-trail[first].X,dy=trail[last].Y-trail[first].Y;
  double vx=dx*1000/dt,vy=dy*1000/dt,threshold=Clip(3*H,820,1280);
  if(Math.Abs(vx)<threshold||Math.Abs(dx)<Math.Max(42,H*.24)||Math.Abs(dx)<Math.Abs(dy)*.72)return false;
  int sign=Math.Sign(dx),end=last;double travel=0;
  for(int i=first+1;i<=last;i++)travel+=Math.Abs(trail[i].X-trail[i-1].X);
  while(end>first&&t-times[end]<38)end--;
  if(Math.Abs(dx)<travel*.86||(trail[last].X-trail[end].X)*sign<.58*threshold*(t-times[end])/1000)return false;
  int margin=(int)Math.Ceiling(H*.42);
  var from=new Point(Clip(center.X,area.Left+margin,area.Right-margin),center.Y);
  double distance=Math.Min(H*1.85,Math.Abs(vx)*.187);
  int x=Clip(from.X+sign*(int)distance,area.Left+margin,area.Right-margin);
  if(Math.Abs(x-from.X)<H*.20)return false;
  int y=Clip(from.Y+(int)(Math.Max(-.7*H,Math.Min(.7*H,vy*.12))),area.Top+H/2,area.Bottom-H/2);
  launch=from;center=new Point(x,y);flightDir=sign;
  flightMs=Clip(365+(int)(Math.Abs(x-from.X)*.55),435,655);
  arc=Math.Min(H*.44,Math.Max(.20*H,H*.29-vy*.042));
  arc=Math.Min(arc,Math.Min(y,from.Y)-area.Top-H*.32);
  StartDrop(t);launchTime=t;dropAt=t+flightMs-300;thrown=true;Store();return true;
 }
 static double Mix(double a,double b,double u){return a+(b-a)*u;}
 PointF ShoeAt(int side,double u){
  double f=Math.Min(1,u/(side<0?.56:.64));
  double width=Math.Round(H*400.0/480);
  double x=Mix(launch.X+flightDir*H*.30+side*H*.037,center.X+side*width*RestShoeX,f);
  double y=Mix(launch.Y+H*.25,center.Y+H*.467,f)-4*f*(1-f)*(arc+H*(side<0?.058:.012));
  return new PointF((float)x,(float)y);
 }
 double RestShoeX{get{return style==0?.396:.369;}}
 Bitmap AirFrame(out Rectangle r){
  double since=tNow-launchTime-flightMs;
  double u=Math.Min(1,Math.Max(0,(tNow-launchTime)/(double)flightMs));
  int h=H,w=(int)Math.Round(h*400.0/480);
  int x=(int)Math.Round(Mix(launch.X,center.X,u*(1.18-.18*u)));
  int y=(int)Math.Round(Mix(launch.Y,center.Y,u)-4*arc*u*(1-u));
  int pad=(int)(H*.55);
  var bounds=new Rectangle(x-pad,y-pad,pad*2,pad*2);
  var left=ShoeAt(-1,u);var right=ShoeAt(1,u);
  foreach(var shoe in new[]{left,right})bounds=Rectangle.Union(bounds,new Rectangle((int)shoe.X-h/10,(int)shoe.Y-h/10,h/5,h/5));
  r=Rectangle.Intersect(bounds,area);
  var frame=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(frame)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.TranslateTransform(-r.X,-r.Y);
   var saved=g.Save();
   g.TranslateTransform(x,y+h*.49f);
   float press=(float)(.08*Math.Sin(Math.PI*Math.Min(1,Math.Max(0,since)/108)));
   g.ScaleTransform(flightDir*(1+press*.26f),1-press);
   g.RotateTransform((float)(-13*Math.Sin(u*Math.PI)-5*(1-u)));
   g.TranslateTransform(-w*.5f,-h*.99f);
   double change=Ease((u-.34)/.19);
   if(change==0||change==1)g.DrawImage(Sprite(change==0?AirStart:AirBrace),0,0,w,h);
   else using(var a=new Bitmap(w,h,PixelFormat.Format32bppPArgb))using(var b=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
    using(var p=Graphics.FromImage(a))p.DrawImage(Sprite(AirBrace),0,0,w,h);
    using(var p=Graphics.FromImage(b))p.DrawImage(Sprite(AirStart),0,0,w,h);
    BlendFrames(a,b,(int)(change*256));g.DrawImage(a,0,0,w,h);
   }
   g.Restore(saved);
   if(since>44){
    using(var landed=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb)){
     using(var paint=Graphics.FromImage(landed)){
      paint.TranslateTransform(center.X-w/2-r.X,center.Y-h/2-r.Y);
      DropFrame(paint,Sprite(21),w,h,tNow,21);
     }
     BlendFrames(frame,landed,(int)(256*Ease((since-44)/125)));
    }
   }
   foreach(int side in new[]{-1,1}){
    var shoe=side<0?left:right;double f=Math.Min(1,u/(side<0?.56:.64));
    Slipper(g,shoe.X,shoe.Y,h*(style==0?.083f:.074f),(float)(side*(6-34*Math.Sin(f*Math.PI))),side);
   }
  }
  return frame;
 }
 static int ThrowTest(){
  using(var p=new Hifumi(true))using(var sheet=new Bitmap(1440,440))using(var g=Graphics.FromImage(sheet)){
   p.simulated=Point.Empty;p.area=new Rectangle(-1600,0,1600,1000);g.Clear(Color.LavenderBlush);
   foreach(int dir in new[]{1,-1})for(int skin=0;skin<2;skin++)for(int size=0;size<5;size++){
    p.style=skin;p.scale=size;p.center=new Point(-800,500);p.edge=p.originEdge=0;p.life.ShakeSit=false;p.EndDrop();
    foreach(int step in new[]{0,5,32}){
     for(int i=0;i<=6;i++)p.TracePointer(new Point(dir*i*step,500-(step==0?i*32:0)),i*16);
     if(step==32)for(int i=7;i<=11;i++)p.TracePointer(new Point(dir*192,500),i*16);
     if(p.TryThrow(step==32?176:96))return 170;
    }
    for(int i=0;i<=96;i++)p.TracePointer(new Point(dir*i*2,500-i/3),i);
    p.ReleasePet(96,new Point(0,500),new Point(dir*192,464));
    var dest=p.center;var origin=p.launch;var work=p.area;if(!p.thrown||!p.dropped||p.life.ShakeSit||(dest.X+800)*dir<=0||dest.Y>=500)return 171;
    foreach(int d in new[]{-1,1})if(p.ShoeAt(d,.67)!=p.ShoeAt(d,1))return 172;
    int j=0;foreach(double u in new[]{.04,.32,.66,1.04,1.5,4.5}){
     p.previewTime=96+(int)(u*p.flightMs);p.UpdateDrop(p.tNow);p.previous=-1;Rectangle r;
     using(var frame=p.Frame(out r)){
      if(!work.Contains(r))return 173;
      if(size==0&&dir==(skin==0?1:-1)){double a=.61;int left=(int)Math.Round(j*240+120+(r.Left-(origin.X+dest.X)*.5)*a);int top=(int)Math.Round(skin*220+133+(r.Top-origin.Y)*a);g.SetClip(new Rectangle(240*j,skin*220,240,220));g.DrawImage(frame,left,top,(int)(frame.Width*a),(int)(frame.Height*a));g.ResetClip();}
     }j++;
    }
    p.previewTime=96+p.flightMs+105;Rectangle impact;using(var mid=p.Frame(out impact)){if(mid.Width<1)return 176;}
    p.UpdateDrop(p.dropAt+4100);if(p.riseAt!=p.dropAt+4100)return 174;
    p.UpdateDrop(p.dropAt+5660);if(p.dropped||p.thrown||p.Seated)return 177;
    p.EndDrop();p.ReleasePet(91000,new Point(0,500),new Point(0,350));if(p.life.ShakeSit||p.dropped||p.riseAt!=-1||p.Seated||p.DisplayPose!=0)return 175;
   }
   sheet.Save("work/throw318.png",ImageFormat.Png);
  }
  return 0;
 }
}
