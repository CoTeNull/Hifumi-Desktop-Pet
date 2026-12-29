using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
partial class Hifumi {
 // The coordinate system here is the source sprite sheet, before mirroring.
 static double Ease(double x){x=Math.Max(0,Math.Min(1,x));return x*x*(3-2*x);}
 float glance;
 bool both;
 int previous=-1;
 long landing=-500,changed=-500;
 long previewTime=-1;long tNow {get{return previewTime>=0?previewTime:clock.ElapsedMilliseconds;}}
 Bitmap outgoing,shown; int fadeMs;
 void SetGrip(){
  var b=Sprite(both?10:9);int w=(int)Math.Round(H*b.Width/(double)b.Height);
  float x=both?(style==0?.51f:.498f):(style==0?.201f:.295f);
  float y=both?.024f:(style==0?.05f:.028f);
  offsetX=w/2-(int)Math.Round(x*w);offsetY=H/2-(int)Math.Round(y*H);
 }
 void Animate(long t){
   tick.Interval=((dropped&&(t-dropAt<1400||riseAt>=0))||t-changed<400||t-landing<260||previous!=32*style+DisplayPose)?18:48;
   PaintPet();
 }
 void Breathe(Graphics g,Bitmap b,int w,int h,long t){
  double phase=t*Math.PI*2/4100;
  float rise=(float)((1+Math.Cos(phase))*.5*h*.013);
  if(edge==0&&!drag&&Laptop&&!asleep&&(DisplayPose==17||DisplayPose==25))rise=0;
  if((DisplayPose==17||DisplayPose==25)&&Typing&&t<motionUntil&&edge==0&&!drag){
   double remaining=(motionUntil-t)/130.0;
   if(style==1){
    // Keep the anime pose nearly still, easing into the regular breathing cycle.
    rise+=(float)(h*.0025*(.5+.5*Math.Cos(t*Math.PI*2/480))*Ease(remaining));
   }else rise+=(float)(h*.006*(.5+.5*Math.Cos(t*Math.PI*2/260))*Math.Min(1,Math.Max(0,remaining)));
  }
  float land=Math.Max(0,Math.Min(1,(t-landing)/260f));
  rise+=(float)(Math.Sin(land*Math.PI)*h*.028*(1-land));
  // Continuous inverse sampling of a single premultiplied surface. The feet never move.
  int pivot=(int)(h*.70),neck=(int)(h*.17);
  using(var surface=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
   using(var painter=Graphics.FromImage(surface)){
    painter.InterpolationMode=InterpolationMode.HighQualityBicubic;
    painter.PixelOffsetMode=PixelOffsetMode.HighQuality;
    painter.DrawImage(b,0,0,w,h);
   }
   if(rise>.001f){
    var data=surface.LockBits(new Rectangle(0,0,w,pivot),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
    try{
     int stride=data.Stride;
     if(rows==null||rows.Length<pivot*stride)rows=new byte[pivot*stride];
     System.Runtime.InteropServices.Marshal.Copy(data.Scan0,rows,0,stride*pivot);
     for(int y=pivot-1;y>=0;y--){
      double u=Math.Max(0,(y-neck)/(double)(pivot-neck));
      double sample=y-rise*(1-u*u*(3-2*u));
      int dest=y*stride,sy=(int)Math.Floor(sample);
      if(sy<0){Array.Clear(rows,dest,stride);continue;}
      if(sy==y)continue;
      int src=sy*stride,weight=(int)((sample-sy)*256);
      for(int x=0;x<stride;x++)rows[dest+x]=(byte)((rows[src+x]*(256-weight)+rows[src+stride+x]*weight+128)>>8);
     }
     System.Runtime.InteropServices.Marshal.Copy(rows,0,data.Scan0,stride*pivot);
    }finally{surface.UnlockBits(data);}
   }
   g.DrawImageUnscaled(surface,0,0);
  }
 }
 byte[] rows;
 double kick,velocity,energy;
 int lastX;long lastTime;
 void BeginSwing(int x,long t){lastX=x;lastTime=t;kick=velocity=energy=0;}
 void StepSwing(int x,long t){
  long elapsed=t-lastTime;if(elapsed<6)return;
  double speed=(x-lastX)*1000.0/elapsed;
  double input=Math.Max(-1,Math.Min(1,speed/1450));
  double dt=Math.Min(.08,elapsed*.001);
  energy=Math.Max(Math.Abs(input),energy*Math.Exp(-dt*5));
  int steps=(int)Math.Ceiling(dt/.006);
  for(int k=0;k<steps;k++){
   double d=dt/steps;
   velocity+=((input*19-kick)*310-velocity*19)*d;
   kick=Math.Max(-23,Math.Min(23,kick+velocity*d));
  }
  lastTime=t;lastX=x;
 }
 static void BlendFrames(Bitmap dst,Bitmap old,int weight){
  var rect=new Rectangle(0,0,dst.Width,dst.Height);
  var a=dst.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
  var b=old.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  try{var x=new byte[a.Stride*dst.Height];var y=new byte[x.Length];
   System.Runtime.InteropServices.Marshal.Copy(a.Scan0,x,0,x.Length);System.Runtime.InteropServices.Marshal.Copy(b.Scan0,y,0,x.Length);
   for(int i=0;i<x.Length;i++)x[i]=(byte)((x[i]*weight+y[i]*(256-weight))>>8);
   System.Runtime.InteropServices.Marshal.Copy(x,0,a.Scan0,x.Length);
  }finally{dst.UnlockBits(a);old.UnlockBits(b);}
 }
 void Eyes(Graphics g,Bitmap b,float x,float y,float rx,float ry,float tilt,float dx,float dy){
  var state=g.Save();g.TranslateTransform(x,y);g.RotateTransform(tilt);
  using(var mask=new GraphicsPath()){
   mask.AddEllipse(-rx,-ry,rx*2,ry*2);
   g.SetClip(mask,CombineMode.Intersect);
   g.SetClip(new RectangleF(-rx,-ry*.58f,2*rx,ry*1.6f),CombineMode.Intersect);
   g.TranslateTransform(dx,dy);g.RotateTransform(-tilt);g.TranslateTransform(-x,-y);
   g.DrawImage(b,0,0,edge<3?725:770,edge<3?887:766);
  }g.Restore(state);
 }
 void Ledged(Graphics g,Bitmap b,int width,int height){
  bool side=edge<3,q=style==0;
  float w=side?725:770,h=side?887:766;
  float s=side?height/h:width/w;
  if(edge==2){g.TranslateTransform(width,0);g.ScaleTransform(-1,1);}
  if(edge==3){g.TranslateTransform(width,height);g.RotateTransform(180);}
  g.ScaleTransform(s,s);
  float ox=side?width/s-w:0,oy=0;
  var state=g.Save();g.TranslateTransform(ox,oy);
  g.DrawImage(b,0,0,w,h);
  float d=glance*(side?21:22);
  if(side){
   if(q){Eyes(g,b,306,520,65,46,26,d,0);Eyes(g,b,472,612,51,40,26,d,0);}
   else{Eyes(g,b,290,459,59,46,26,d,0);Eyes(g,b,458,548,54,45,26,d,0);}
  }else{
   if(q){Eyes(g,b,276,540,67,40,0,d,0);Eyes(g,b,494,540,66,40,0,d,0);}
   else{Eyes(g,b,274,488,65,45,0,d,0);Eyes(g,b,506,488,65,45,0,d,0);}
  }
  g.Restore(state);
  // Fingers remain on the desktop sill as the face slides behind it.
  using(var path=new GraphicsPath()){
   if(side){
    if(q){path.AddEllipse(46,443,82,129);}
    else{path.AddEllipse(3,323,98,145);}
    var clip=g.Save();g.TranslateTransform(q?-46:-3,0);g.SetClip(path);g.DrawImage(b,0,0,w,h);g.Restore(clip);
    path.Reset();if(q)path.AddEllipse(44,687,96,137);else path.AddEllipse(3,664,102,150);
    g.TranslateTransform(q?-44:-3,(float)((q?-74:-95)*(1-hover)));
   }else{
    if(q){path.AddEllipse(158,650,128,95);path.AddEllipse(484,649,128,98);}
    else{path.AddEllipse(68,614,164,120);path.AddEllipse(555,615,156,119);}
    g.TranslateTransform(0,height/s-(q?744:732));
   }
   g.SetClip(path);g.DrawImage(b,0,0,w,h);
  }
 }
 void Lift(Graphics g,Bitmap b,int width,int height){
  float w=984,h=1598;
  g.ScaleTransform(width/w,height/h);
  float knee=style==0?1248:1152,mid=style==0?(both?519:491):501;
  var st=g.Save();g.SetClip(new RectangleF(0,0,w,knee+2));g.DrawImage(b,0,0,w,h);g.Restore(st);
  double t=(clock.ElapsedMilliseconds-start)*.008;
  float strength=(float)(.63+.37*Math.Cos(t*.39)+energy*1.75);
  for(int i=0;i<2;i++){
   float joint=mid+(i==0?-55:55);
   var state=g.Save();g.SetClip(new RectangleF(0,knee,w,h-knee));
   g.TranslateTransform(joint,knee);g.RotateTransform((float)kick+(i==0?1:-1)*strength*(float)(1.4+1.4*Math.Sin(t+i*3.14)));g.TranslateTransform(-joint,-knee);
   g.SetClip(new RectangleF(i==0?0:mid,knee-44,i==0?mid:w-mid,h-knee+44),CombineMode.Intersect);g.DrawImage(b,0,0,w,h);g.Restore(state);
  }

 }
 Rectangle PetBounds(out Bitmap b){
  if(edge!=0){
   bool side=edge<3;b=Sprite(side?11:12);
   double a=hover*hover*(3-2*hover);
   int h=Math.Max(44,(int)Math.Round(H*(style==0?.32:.215)));
   int w=side?(int)(h*725.0/887):h;
   if(side)w=(int)Math.Round(w*((style==0?.59:.62)+a*(style==0?.345:.375)));
   else h=(int)Math.Round(h*((style==0?.77:.715)+a*(style==0?.201:.24)));
   return new Rectangle(edge==1?area.Left:edge==2?area.Right-w:center.X-w/2,edge==3?area.Top:edge==4?area.Bottom-h:center.Y-h/2,w,h);
  }
  b=Sprite(drag?(both?10:9):DisplayPose);int width=(int)Math.Round(H*b.Width/(double)b.Height);
  Point c=drag?new Point(Pointer.X+offsetX,Pointer.Y+offsetY):center;
  return new Rectangle(c.X-width/2,c.Y-H/2,width,H);
 }
 Bitmap Frame(out Rectangle r){
  Bitmap b;r=PetBounds(out b);int selected=drag||edge!=0?-1:DisplayPose;
  if(selected>=0)b=Sprite(selected);
  var canvas=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(canvas)){
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   if(edge!=0){Ledged(g,b,r.Width,r.Height);if(Working){g.ResetTransform();g.ResetClip();Progress(g,r.Width,r.Height,tNow,true);}}else if(drag)Lift(g,b,r.Width,r.Height);else {
    long t=tNow;int active=selected;int key=style*32+active;
    if(previous!=key){
     if(outgoing!=null)outgoing.Dispose();outgoing=null;
     if(previous>=0&&shown!=null&&shown.Size==canvas.Size)outgoing=shown.Clone(new Rectangle(Point.Empty,shown.Size),PixelFormat.Format32bppPArgb);
     fadeMs=dropped?DropFade(active):previous%32==24?110:active>=18&&previous%32>=18?170:active==18||previous%32==18?440:active==17?85:previous%32==17?210:290;
     previous=key;changed=active==17?t-18:t;
    }

    if(dropped&&active!=18&&active!=25&&active!=26)DropFrame(g,b,r.Width,r.Height,t,active);
    else PoseFrame(g,b,r.Width,r.Height,t,active);
    if(((active==17||active==25)&&t<motionUntil)||(Working&&(active==6||active==26)))Progress(g,r.Width,r.Height,t,false);
   }
  }
  if(!drag&&edge==0){
   long age=tNow-changed;
   if(outgoing!=null){
    if(age<fadeMs&&outgoing.Size==canvas.Size)BlendFrames(canvas,outgoing,(int)(256*Ease(age/(double)fadeMs)));
    else{outgoing.Dispose();outgoing=null;}
   }
   if(shown==null||shown.Size!=canvas.Size){if(shown!=null)shown.Dispose();shown=new Bitmap(canvas.Width,canvas.Height,PixelFormat.Format32bppPArgb);}
   using(var g=Graphics.FromImage(shown)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(canvas,0,0);}
  }else previous=-1;
  if(dropped&&!drag&&edge==0)using(var shoes=Graphics.FromImage(canvas))DrawShoes(shoes,r.Width,r.Height,tNow,selected);
  return canvas;
 }
 void PaintPet(){Rectangle r;using(var canvas=Frame(out r))Present(canvas,r.Location);PlaceSpeech(r);}
}













