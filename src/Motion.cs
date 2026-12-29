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
 Bitmap breathSurface,scaledPose,poseSource;
 protected override void Dispose(bool disposing){
  if(disposing&&breathSurface!=null){breathSurface.Dispose();breathSurface=null;}
  if(disposing&&scaledPose!=null){scaledPose.Dispose();scaledPose=null;}
  base.Dispose(disposing);
 }
 Bitmap outgoing,shown; int fadeMs;
 void SetGrip(){
  var b=Sprite(both?10:9);int w=(int)Math.Round(H*b.Width/(double)b.Height);
  float x=both?(style==0?.51f:.498f):(style==0?.201f:.295f);
  float y=both?.024f:(style==0?.05f:.028f);
  offsetX=w/2-(int)Math.Round(x*w);offsetY=H/2-(int)Math.Round(y*H);
 }
 int RestInterval(){
  if(!life.Eco||Working||Typing||ailyBusy||PhoneActive||drag||down||blinking||DisplayPose==PlaySojiro)return 48;
  return asleep?180:idleMs>=60000?96:48;
 }
 void Animate(long t){
   tick.Interval=((Typing&&t<motionUntil&&(DisplayPose==17||DisplayPose==25))||(dropped&&(t-dropAt<(life.ShakeSit?ShoesGone:1400)||riseAt>=0))||t-changed<400||t-landing<260||previous!=32*style+DisplayPose)?18:RestInterval();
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
  bool pressing=PhoneActive&&t<phoneTap&&!drag&&edge==0&&(DisplayPose==3||DisplayPose==SeatedPhone);
  float land=Math.Max(0,Math.Min(1,(t-landing)/260f));
  rise+=(float)(Math.Sin(land*Math.PI)*h*.028*(1-land));
  // Continuous inverse sampling of a single premultiplied surface. The feet never move.
  int pivot=(int)(h*.70),neck=(int)(h*.17);
  if(breathSurface==null||breathSurface.Width!=w||breathSurface.Height!=h){
   if(breathSurface!=null)breathSurface.Dispose();
   if(scaledPose!=null)scaledPose.Dispose();
   poseSource=null;
   breathSurface=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
   scaledPose=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
  }
  // Only resample when the underlying immutable sprite or requested size changes.
  if(poseSource!=b){
   using(var painter=Graphics.FromImage(scaledPose)){
    painter.Clear(Color.Transparent);
    painter.InterpolationMode=InterpolationMode.HighQualityBicubic;
    painter.PixelOffsetMode=PixelOffsetMode.HighQuality;
    painter.DrawImage(b,0,0,w,h);
   }
   poseSource=b;
  }
  var surface=breathSurface;
  {
   using(var painter=Graphics.FromImage(surface)){
    painter.CompositingMode=CompositingMode.SourceCopy;
    painter.DrawImageUnscaled(scaledPose,0,0);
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
   if(Typing&&t<motionUntil&&edge==0&&!drag&&(DisplayPose==17||DisplayPose==25))TypeHands(surface,w,h,t,DisplayPose==25);
   if(pressing||(!drag&&edge==0&&DisplayPose==PlaySojiro))MoveHands(surface,w,h,t,rise);
   g.DrawImageUnscaled(surface,0,0);
  }
 }
 long strokeStart;
 bool farFirst=true;
 // Coordinates on the 400 x 480 sprite. Stay behind the sloping laptop lid.
 void TypeHands(Bitmap surface,int w,int h,long t,bool seated){
  double scale=h/480.0;
  double step=style==0?205:215;
  double elapsed=Math.Max(0,t-strokeStart);
  int beat=(int)(elapsed/step);
  double phase=elapsed/step-beat;
  bool far=seated&&((beat%2!=0)^farFirst);
  double cx=seated?(style==0?225:218):(style==0?202:198);
  double cy=seated?(style==0?385:390):(style==0?246:171);
  double lid=seated?(style==0?242:237):(style==0?212:207);
  double power=Ease((motionUntil-t)/75.0);
  int x0=Math.Max(0,(int)((cx-44)*scale)),x1=Math.Min(w,(int)Math.Ceiling((lid+12)*scale));
  int y0=Math.Max(0,(int)((cy-40)*scale)),y1=Math.Min(h,(int)Math.Ceiling((cy+18)*scale));
  var region=new Rectangle(x0,y0,x1-x0,y1-y0);
  var data=surface.LockBits(region,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
  try{
   int pitch=data.Stride,len=pitch*region.Height;
   if(phoneSrc==null||phoneSrc.Length<len){phoneSrc=new byte[len];phoneDst=new byte[len];}
   for(int y=0;y<region.Height;y++)System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0,y*pitch),phoneSrc,y*pitch,region.Width*4);
   for(int x=0;x<region.Width;x++){
    double u=(x0+x+.5)/scale-cx;
    // Knuckles lift first, then the index and middle fingers land in succession.
    double p=phase-.10*Ease((u+12)/21);
    double lift=Ease(p/.43)*Ease((.89-p)/.40)*power;
    double reach=Ease((u+43)/43);
    double near=(seated?6.8:5.6)*reach*(far?.08:1);
    double back=seated?5.5*Ease((u+2)/14)*(far?1:.05):0;
    for(int y=0;y<region.Height;y++){
     double v=(y0+y+.5)/scale-cy;
     double mask=Ease((lid-cx-u-(seated?.32*v:0))/2.5);
     double wrist=Ease((v+29)/22)*Ease(((seated?14:10)-v)/9);
     double rear=Ease((v+37)/19)*Ease((-v-1)/9);
     double offset=lift*mask*scale*(near*wrist+back*rear);
     double srcY=Math.Min(region.Height-1,y+offset);
     int row=(int)srcY,frac=(int)((srcY-row)*256);
     int src=row*pitch+x*4,dst=y*pitch+x*4;
     if(frac==0){for(int c=0;c<4;c++)phoneDst[dst+c]=phoneSrc[src+c];continue;}
     for(int c=0;c<4;c++)phoneDst[dst+c]=(byte)((phoneSrc[src+c]*(256-frac)+phoneSrc[src+pitch+c]*frac+128)>>8);
    }
   }
   // Only copy the locked rectangle, as the stride spans the entire window.
   for(int y=0;y<region.Height;y++)System.Runtime.InteropServices.Marshal.Copy(phoneDst,y*pitch,IntPtr.Add(data.Scan0,y*pitch),region.Width*4);
  }finally{surface.UnlockBits(data);}
 }
 byte[] rows,phoneSrc,phoneDst;
 void MoveHands(Bitmap surface,int w,int h,long t,float rise){
  bool seated=DisplayPose==SeatedPhone;
  double scale=h/480.0,cy=(seated?(style==0?328:340):(style==0?222:191))*scale+rise*(seated?.02:.65),cx=(seated?(style==0?247:231):(style==0?227:201))*scale;
  if(seated)scale*=style==0?1.06:1.1;
  double wave=Math.Sin(t*2*Math.PI/435),strength=Ease((phoneTap-t)/145.0);
  bool petting=DisplayPose==PlaySojiro;
  if(petting){
   cx=(style==0?245:240)*scale;cy=(style==0?381:386)*scale;
   double cycle=(t-changed)%3200;
   wave=cycle<1400?Math.Pow(Math.Sin(cycle*Math.PI/700),2):0;
   if(wave<.001)return;
   scale*=1.55;
  }
  int top=Math.Max(0,(int)(cy-46*scale)),bottom=Math.Min(h,(int)(cy+46*scale));
  var data=surface.LockBits(new Rectangle(0,top,w,bottom-top),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
  try{
   int stride=data.Stride,len=stride*(bottom-top);if(phoneSrc==null||phoneSrc.Length<len){phoneSrc=new byte[len];phoneDst=new byte[len];}
   System.Runtime.InteropServices.Marshal.Copy(data.Scan0,phoneSrc,0,len);Buffer.BlockCopy(phoneSrc,0,phoneDst,0,len);
   for(int y=top+1;y<bottom-1;y++)for(int x=Math.Max(0,(int)(cx-48*scale));x<Math.Min(w,cx+48*scale);x++){
    double u=(x-cx)/scale,v=(y-cy)/scale,dx=(Math.Abs(u)-(style==0?17:12))/21,dy=v/24;
    double hand=Ease(1-dx*dx-dy*dy),phone=Ease(1-u*u/1600-v*v/1600);
    double shift=petting?-wave*scale*2.6*phone:strength*scale*(hand*(u<0?wave:-wave)*4+phone*1.4*Math.Cos(t*4*Math.PI/435));
    if(Math.Abs(shift)<.01)continue;
    double sy=y-top-shift;int row=(int)Math.Floor(sy);if(row<0||row+1>=bottom-top)continue;
    int src=row*stride+x*4,dst=(y-top)*stride+x*4,f=(int)((sy-row)*256);
    for(int c=0;c<4;c++)phoneDst[dst+c]=(byte)((phoneSrc[src+c]*(256-f)+phoneSrc[src+stride+c]*f+128)>>8);
   }
   System.Runtime.InteropServices.Marshal.Copy(phoneDst,0,data.Scan0,len);
  }finally{surface.UnlockBits(data);}
 }
 double kick,velocity,energy;
 int lastX;long lastTime;
 void BeginSwing(int x,long t){lastX=x;lastTime=t;kick=velocity=energy=0;ResetShake(x,t);}
 void StepSwing(int x,long t){
  long elapsed=t-lastTime;if(elapsed<6)return;
  TrackShake(x,t);
  double speed=(x-lastX)*1000.0/elapsed;
  double input=Math.Max(-1,Math.Min(1,speed/1450));
  double dt=Math.Min(.08,elapsed*.001);
  energy=Math.Max(Math.Abs(input),energy*Math.Exp(-dt*5));
  int steps=(int)Math.Ceiling(dt/.006);
  for(int k=0;k<steps;k++){
   double d=dt/steps;
   swayRate+=((input*(reversals>=1?21:5)-sway)*235-swayRate*17)*d;
   sway=Math.Max(-16,Math.Min(16,sway+swayRate*d));
   velocity+=((input*(reversals>=1?26:19)-kick)*310-velocity*19)*d;
   kick=Math.Max(-23,Math.Min(23,kick+velocity*d));
  }
  lastTime=t;lastX=x;
 }
 byte[] blendA,blendB;
 void BlendFrames(Bitmap dst,Bitmap old,int weight){
  var rect=new Rectangle(0,0,dst.Width,dst.Height);
  var a=dst.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
  var b=old.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  try{
   int count=a.Stride*dst.Height;
   if(blendA==null||blendA.Length<count){blendA=new byte[count];blendB=new byte[count];}
   var x=blendA;var y=blendB;
   System.Runtime.InteropServices.Marshal.Copy(a.Scan0,x,0,count);
   System.Runtime.InteropServices.Marshal.Copy(b.Scan0,y,0,count);
   for(int i=0;i<count;i++)x[i]=(byte)((x[i]*weight+y[i]*(256-weight))>>8);
   System.Runtime.InteropServices.Marshal.Copy(x,0,a.Scan0,count);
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
  var bounds=new Rectangle(c.X-width/2,c.Y-H/2,width,H);if(drag)bounds.Inflate(DragPad,DragInset);return bounds;
 }
 Bitmap Frame(out Rectangle r){
  if(thrown&&dropped&&!drag&&edge==0&&tNow-launchTime<flightMs+169)return AirFrame(out r);
  Bitmap b;r=PetBounds(out b);int selected=drag||edge!=0?-1:DisplayPose;
  if(selected>=0)b=Sprite(selected);
  var canvas=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(canvas)){
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   if(edge!=0){Ledged(g,b,r.Width,r.Height);if(Working){g.ResetTransform();g.ResetClip();Progress(g,r.Width,r.Height,tNow,true);}}else if(drag)SwingArt(g,b,r.Width,r.Height);else {
    long t=tNow;int active=selected;int key=style*32+active;
    if(previous!=key){
     if(outgoing!=null)outgoing.Dispose();outgoing=null;
     if(previous>=0&&shown!=null&&shown.Size==canvas.Size)outgoing=shown.Clone(new Rectangle(Point.Empty,shown.Size),PixelFormat.Format32bppPArgb);
     fadeMs=(active>=Daydream||previous>=Daydream)&&IsSeatFrame(active)&&(previous>=Daydream||IsSeatFrame(previous%32))?290:dropped?DropFade(active):IsSeatFrame(active)&&IsSeatFrame(previous%32)?230:previous%32==24?110:active>=18&&previous%32>=18?170:active==18||previous%32==18?440:active==17?85:previous%32==17?210:290;
     previous=key;changed=active==17?t-18:t;
    }

    if(dropped&&!IsSeatFrame(active))DropFrame(g,b,r.Width,r.Height,t,active);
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
  if(dropped&&!drag&&edge==0&&(!life.ShakeSit||tNow-dropAt<ShoesGone))using(var shoes=Graphics.FromImage(canvas))DrawShoes(shoes,r.Width,r.Height,tNow,selected);
  return canvas;
 }
 void PaintPet(){Rectangle r;using(var canvas=Frame(out r))Present(canvas,r.Location);PlaceSpeech(r);}
}
