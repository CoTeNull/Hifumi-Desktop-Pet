using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
partial class Hifumi {
 Settings panel;
 void Options(){
  if(panel==null||panel.IsDisposed)panel=new Settings(this);
  var p=Pointer;var a=Screen.FromPoint(p).WorkingArea;
  panel.Location=new Point(Clip(p.X+panel.Width+14<a.Right?p.X+10:p.X-panel.Width-10,a.Left,a.Right-panel.Width),Clip(p.Y-50,a.Top,a.Bottom-panel.Height));
  panel.looks=false;panel.Show();panel.Activate();panel.Invalidate();
 }
 class Settings:Form{
  Hifumi pet;float z;int hot=-1;List<Rectangle> hits=new List<Rectangle>();
  const int ink=0x412e40,berry=0x93395b,muted=0x836978;
  static Color C(int c){return Color.FromArgb(255,c>>16,(c>>8)&255,c&255);}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ClassStyle|=0x20000;p.ExStyle|=0x80;return p;}}
  static GraphicsPath Round(Rectangle r,int rad){var p=new GraphicsPath();int d=rad*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  public Settings(Hifumi h){
   pet=h;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;BackColor=C(0xfffcfb);
   using(var g=CreateGraphics())z=Math.Min(g.DpiX/96f,(Screen.FromPoint(h.Pointer).WorkingArea.Height-20)/554f);
   ClientSize=new Size((int)(376*z),(int)(554*z));using(var p=Round(ClientRectangle,(int)(20*z)))Region=new Region(p);
   Deactivate+=(s,e)=>Hide();KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Hide();};
  }
  static void TextAt(Graphics g,string t,Rectangle r,int size,int color,bool bold=false,bool left=false){
   using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   using(var b=new SolidBrush(C(color)))using(var fmt=new StringFormat{Alignment=left?StringAlignment.Near:StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})g.DrawString(t,f,b,r,fmt);
  }
  void Box(Graphics g,Rectangle r,int rad,int fill,int stroke=0){
   using(var path=Round(r,rad))using(var brush=new SolidBrush(C(fill))){g.FillPath(brush,path);if(stroke!=0)using(var pen=new Pen(C(stroke),1.3f))g.DrawPath(pen,path);}
  }
  void Button(Graphics g,Rectangle r,string t,bool selected=false,bool danger=false){
   bool over=hot==hits.Count;hits.Add(r);
   Box(g,r,10,selected?berry:over?0xf7e0e8:0xf5eff2);TextAt(g,t,r,13,selected?0xffffff:danger?berry:ink,selected);
  }
  public bool looks;
  void IconAt(Graphics g,int id,int x,int y,int color){
   var state=g.Save();g.TranslateTransform(x,y);
   using(var p=new Pen(C(color),1.85f)){
    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
    if(id==0){g.DrawEllipse(p,1,4,18,18);g.DrawLine(p,8,1,12,1);g.DrawLine(p,10,4,10,1);g.DrawLine(p,10,9,10,14);g.DrawLine(p,10,14,13,16);}
    if(id==1){using(var a=Round(new Rectangle(2,2,17,19),4))g.DrawPath(p,a);g.DrawLines(p,new[]{new Point(6,8),new Point(9,11),new Point(15,6)});g.DrawLine(p,6,16,14,16);}
    if(id==2){g.DrawBezier(p,10,1,8,6,1,11,3,16);g.DrawBezier(p,3,16,6,23,17,22,18,15);g.DrawBezier(p,18,15,19,11,13,5,10,1);g.DrawArc(p,6,10,9,8,94,74);}
    if(id==3){g.DrawEllipse(p,10,1,5,5);g.DrawLine(p,12,8,10,13);g.DrawLines(p,new[]{new Point(10,13),new Point(17,13),new Point(19,20)});g.DrawLines(p,new[]{new Point(2,6),new Point(5,16),new Point(14,16)});g.DrawLine(p,8,17,8,21);}
    if(id==4){g.DrawBezier(p,10,19,-10,6,7,-2,10,7);g.DrawBezier(p,10,7,15,-2,30,6,10,19);}
    if(id==5){g.DrawEllipse(p,7,2,7,7);g.DrawArc(p,2,12,17,13,180,180);}
    if(id==7){g.DrawPolygon(p,new[]{new Point(1,4),new Point(20,4),new Point(20,16),new Point(9,16),new Point(4,20),new Point(4,16),new Point(1,16)});g.DrawLine(p,6,10,15,10);}
    if(id==6){for(int k=0;k<3;k++){int cy=4+7*k,cx=k==1?14:7;g.DrawLine(p,2,cy,cx-3,cy);g.DrawEllipse(p,cx-2,cy-2,4,4);g.DrawLine(p,cx+3,cy,19,cy);}}
   }g.Restore(state);
  }
  void Dashboard(Graphics g){
   var j=pet.life;
   // Two independent services and a persistent focus control.
   for(int k=0;k<2;k++){
    int x=16+176*k;var r=new Rectangle(x,93,168,83);bool over=hot==hits.Count;hits.Add(r);
    using(var path=Round(r,15))using(var br=new LinearGradientBrush(r,C(k==0?(over?0x603f62:0x392843):(over?0x484978:0x34385b)),C(k==0?0x98546f:0x6964a2),33f))g.FillPath(br,path);
    if(k==0){
     using(var pen=new Pen(C(0xffdeea),2.1f)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLines(pen,new[]{new Point(x+15,113),new Point(x+21,119),new Point(x+15,125)});g.DrawLine(pen,x+23,125,x+30,125);}
    }else IconAt(g,7,x+12,108,0xeeeaff);
    TextAt(g,k==0?"Codex":"与她对话",new Rectangle(x+39,103,98,31),16,0xffffff,true,true);
    TextAt(g,"↗",new Rectangle(x+134,104,24,28),15,0xffeff8);
    int dot=k==0?(pet.Working?0xffd68f:pet.connected&&j.LinkCodex?0x97efd2:0xd5c6d3):(pet.unread>0?0xffd68f:pet.agent.Ready?0x97efd2:0xd5c6ee);
    using(var b=new SolidBrush(C(dot)))g.FillEllipse(b,x+16,148,7,7);
    TextAt(g,k==0?pet.CodeStatus():pet.AilyHint,new Rectangle(x+28,137,138,28),12,0xffeff8,false,true);
   }
   bool stopped=j.End==DateTime.MinValue;
   var focus=new Rectangle(16,187,344,76);
   Box(g,focus,14,hot==3?0xffedf2:0xfff3f5,0xf2dbe4);
   hits.Add(new Rectangle(16,187,235,76));
   using(var pen=new Pen(C(0xefd9e1),3))g.DrawEllipse(pen,32,204,42,42);
   double progress=stopped?0:1-pet.LeftSeconds()/(60.0*Math.Max(1,j.Rest?j.Break:j.Minutes));
   using(var pen=new Pen(C(berry),3)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,32,204,42,42,-90,(float)(Math.Max(.04,Math.Min(progress,1))*359));}
   IconAt(g,0,43,214,berry);
   TextAt(g,stopped?"番茄专注":j.Paused?"计时已暂停":j.Rest?"休息中":"专注中",new Rectangle(89,194,155,27),14,ink,true,true);
   TextAt(g,stopped?j.Minutes+" 分钟  ·  坐下陪你":pet.TimeText()+"    查看计时  ›",new Rectangle(89,221,155,28),12,muted,false,true);
   Button(g,new Rectangle(253,207,91,36),stopped?"开始专注":j.Paused?"继续":"暂停",true);
   int count=j.Tasks.FindAll(t=>!t.Done).Count;
   string[] labels={"待办提醒","互动喂食","喝水提醒","久坐提醒"};
   string[] hints={count==0?"添加待办":count+" 项待办",j.Coins+" 金币",j.Water==0?"已关闭":j.Water+" 分钟",j.Chair==0?"已关闭":j.Chair+" 分钟"};
   int[] ids={1,4,2,3},colors={0x7654a1,berry,0x2c7f7b,0xb5713b},fills={0xf3edfc,0xfde9ef,0xe4f5f1,0xffefdf};
   for(int i=0;i<4;i++){
    int x=16+176*(i%2),y=275+i/2*70;
    var r=new Rectangle(x,y,168,62);Box(g,r,12,hot==hits.Count?fills[i]:0xffffff,0xeee1e8);hits.Add(r);
    Box(g,new Rectangle(x+10,y+13,36,36),12,fills[i]);IconAt(g,ids[i],x+18,y+20,colors[i]);
    TextAt(g,labels[i],new Rectangle(x+55,y+6,108,26),14,ink,true,true);
    TextAt(g,hints[i],new Rectangle(x+55,y+30,108,24),11,muted,false,true);
   }
   for(int k=0;k<2;k++){
    int x=16+k*176;var r=new Rectangle(x,416,168,41);
    if(hot==hits.Count)Box(g,r,10,0xf8edf2);hits.Add(r);IconAt(g,5+k,x+12,426,berry);
    TextAt(g,k==0?"外观与动作":"偏好设置",new Rectangle(x+42,416,109,41),13,ink,true,true);
    TextAt(g,"›",new Rectangle(x+140,416,20,41),18,muted);
   }
   using(var line=new Pen(C(0xf1e6eb)))g.DrawLine(line,20,465,356,465);
   Button(g,new Rectangle(16,481,112,41),j.Silent?"退出免打扰":"免打扰",j.Silent);
   Button(g,new Rectangle(135,481,108,41),"回到桌面");
   Button(g,new Rectangle(250,481,110,41),"退出桌宠",false,true);
  }
  void MainClick(int n){
   if(n==9){looks=true;hot=-1;Invalidate();return;}
   if(n==4){
    if(pet.life.End==DateTime.MinValue)pet.BeginFocus(false);else pet.PauseFocus();
    pet.PaintPet();Invalidate();return;
   }
   if(n==11){pet.life.Silent=!pet.life.Silent;pet.Store();pet.HideSpeech();pet.RefreshResult();Invalidate();return;}
   Hide();
   if(n==1)pet.OpenCodex();
   if(n==2)pet.OpenAily();
   if(n==3||n==5||n==6||n==10)pet.OpenHome(n==3?1:n==5?2:n==6?0:3);
   if(n==7||n==8)pet.OpenHome(3,n==7?1:2);
   if(n==12){pet.hidden=false;pet.SyncVisibility();pet.Reset();pet.PaintPet();pet.Save();}
   if(n==13)pet.Close();
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.ScaleTransform(z,z);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   hits.Clear();
   using(var grad=new LinearGradientBrush(new Rectangle(0,0,376,83),C(0xfce6ed),C(0xf2ecfb),0f))g.FillRectangle(grad,0,0,376,82);
   g.DrawImage(pet.Sprite(12),14,13,69,69);
   TextAt(g,pet.life.Name,new Rectangle(94,12,214,32),21,ink,true,true);
   TextAt(g,looks?"外观与动作":(pet.style==0?"经典 Q 版":"动漫版")+"   ·   "+(pet.dropped&&pet.riseAt>=0?"穿鞋起身":pet.DisplayPose==Daydream?"托腮发呆":pet.DisplayPose==PlaySojiro?"陪宗次郎玩":pet.DisplayPose==SeatedPhone?"坐着看手机":pet.DisplayPose==3?"手机聊天":pet.DisplayPose==25?"坐着打字":pet.DisplayPose==26?"坐着思考":pet.life.ShakeSit?"上提起身":pet.dropped?"跌坐休息":pet.Seated?"坐姿陪伴":pet.Typing?"打字中":pet.asleep?"小睡中":"陪伴中"),new Rectangle(95,43,220,22),12,muted,false,true);
   var close=new Rectangle(326,23,32,32);hits.Add(close);Box(g,close,16,hot==0?0xffdae4:0xfffafc);
   using(var pen=new Pen(C(muted),1.6f)){g.DrawLine(pen,337,34,347,44);g.DrawLine(pen,347,34,337,44);}
   if(!looks){Dashboard(g);return;}
   TextAt(g,"形象",new Rectangle(20,93,120,25),15,ink,true,true);
   for(int i=0;i<2;i++){
    bool active=i==pet.style;int x=20+172*i;var r=new Rectangle(x,125,164,70);
    Box(g,r,13,active?0xfce9ef:hot==hits.Count?0xf9eef5:0xf6f2f5,active?0xc15b7e:0xece3e9);hits.Add(r);
    var state=g.Save();using(var cut=Round(r,13))g.SetClip(cut);var pic=pet.cache.ContainsKey(i*32+8)?pet.cache[i*32+8]:pet.cache[i*32+8]=Read(i*32+8);
    int w=i==0?118:166;g.DrawImage(pic,x+(i==0?-22:-47),131,w,(int)(w*1.2));g.Restore(state);
    TextAt(g,i==0?"经典 Q 版":"动漫版",new Rectangle(x+72,141,88,36),14,active?berry:ink,true);
    if(active)using(var dot=new SolidBrush(C(berry)))g.FillEllipse(dot,x+145,135,8,8);
   }
   TextAt(g,"桌宠大小",new Rectangle(20,209,150,23),15,ink,true,true);
   TextAt(g,"像素  px",new Rectangle(298,209,62,23),12,muted);
   for(int i=0;i<5;i++)Button(g,new Rectangle(20+68*i,240,63,33),heights[i].ToString(),pet.scale==i);
   TextAt(g,"陪伴动作",new Rectangle(20,290,125,24),15,ink,true,true);
   Button(g,new Rectangle(157,285,99,30),"鸭子坐",pet.fixedPose==18);
   Button(g,new Rectangle(265,285,91,30),"自动轮换",pet.fixedPose<0);
   for(int i=0;i<9;i++)Button(g,new Rectangle(20+i%3*114,324+i/3*39,108,33),names[i],pet.fixedPose==i);
   using(var line=new Pen(C(0xeee3e9)))g.DrawLine(line,20,447,356,447);
   Button(g,new Rectangle(20,466,336,44),"‹    返回功能首页",true);
  }
  int Hit(Point p){return hits.FindIndex(r=>r.Contains((int)(p.X/z),(int)(p.Y/z)));}
  protected override void OnMouseMove(MouseEventArgs e){int n=Hit(e.Location);if(n!=hot){hot=n;Cursor=n>=0?Cursors.Hand:Cursors.Default;Invalidate();}}
  protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();}
  protected override void OnMouseClick(MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;int n=Hit(e.Location);if(n<0)return;
   if(n==0){Hide();return;}if(!looks){MainClick(n);return;}if(n==8){pet.fixedPose=18;pet.Normal();if(pet.edge!=0)pet.Reset();pet.Save();pet.PaintPet();Invalidate();return;}if(n>8)n--;if(n==18){looks=false;hot=-1;Invalidate();return;}
   if(n<=2)pet.style=n-1;else if(n<=7)pet.scale=n-3;else if(n<=17){pet.fixedPose=n-9;pet.Normal();if(pet.fixedPose<0){pet.until=pet.tNow+350;}if(pet.edge!=0)pet.Reset();}
   pet.WarmDrop();pet.Clamp();pet.PaintPet();pet.Save();Invalidate();
  }
 }
 void Setup(){
  tray=new NotifyIcon{Icon=TrayFace(),Text="日富美 · 右键设置，双击找回",Visible=true};
  tray.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)Options();};
  tray.BalloonTipClicked+=(s,e)=>{OpenResult();};
  tray.DoubleClick+=(s,e)=>{hidden=false;Show();Reset();PaintPet();Save();};
 }
}
