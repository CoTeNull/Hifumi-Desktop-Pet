using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
partial class Hifumi {
 bool PhoneActive{get{return ChatOpen&&ailyForm.Visible&&ailyForm.WindowState!=FormWindowState.Minimized;}}
 long phoneTap;
 static readonly Color inkPhone=Color.FromArgb(70,43,66),paperPhone=Color.FromArgb(251,241,245);
 class PocketButton:Button{
  bool hover;
  public bool smiling;
  public PocketButton(){
   DoubleBuffered=true;Cursor=Cursors.Hand;BackColor=paperPhone;
   AccessibleName="关闭会话，收起手机";Name="PocketButton";
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(paperPhone);g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TranslateTransform(20,20);
   using(var fill=new SolidBrush(hover||smiling?Color.FromArgb(255,210,225):Color.FromArgb(245,222,232)))
   using(var pen=new Pen(Color.FromArgb(140,55,90),2f)){
    pen.StartCap=pen.EndCap=LineCap.Round;
    int r=hover||smiling?18:16;g.FillEllipse(fill,-r,-r,2*r,2*r);
    if(smiling){
     g.FillEllipse(Brushes.LightCoral,-13,1,5,3);g.FillEllipse(Brushes.LightCoral,8,1,5,3);
     g.DrawArc(pen,-10,-5,6,6,200,140);g.DrawArc(pen,4,-5,6,6,200,140);
     g.DrawArc(pen,-4,-1,8,7,24,132);
    }else{
     if(hover)g.RotateTransform(-12);
     g.DrawLine(pen,-5,-5,5,5);g.DrawLine(pen,5,-5,-5,5);
    }
    if(Focused&&ShowFocusCues)g.DrawEllipse(pen,-18,-18,36,36);
   }
  }
 }
 void PocketPhone(){
  var f=ailyForm as PhoneForm;
  if(f==null||!PhoneActive||f.pocket.Enabled)return;
  phoneTap=0;
  f.Tuck(delegate{if(!Seated&&!dropped&&!drag&&edge==0&&fixedPose<0&&DisplayPose==0)Flash(1,1250);});
 }
 class PhoneForm:Form{  public readonly Timer pocket=new Timer{Interval=15};
  readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
  int originalTop;
  Action after;
  public void Tuck(Action done){
   originalTop=Top;after=done;
   var button=(PocketButton)Controls["PocketButton"];
   button.smiling=true;button.Invalidate();
   Enabled=false;elapsed.Restart();pocket.Start();
  }
  public void CancelTuck(){
   if(!pocket.Enabled)return;
   pocket.Stop();elapsed.Stop();after=null;
   Top=originalTop;Opacity=1;Enabled=true;
   var button=Controls["PocketButton"] as PocketButton;
   if(button!=null){button.smiling=false;button.Invalidate();}
  }
  void AnimateTuck(object sender,EventArgs e){
   double t=Math.Max(0,Math.Min(1,(elapsed.ElapsedMilliseconds-140)/220.0));
   if(t>=1){
    var done=after;Hide();CancelTuck();if(done!=null)done();return;
   }
   if(t>0){Top=originalTop+(int)Math.Round(22*t*t);Opacity=1-t*t*(3-2*t);}
  }
  public bool phone;
  readonly Timer minute=new Timer{Interval=15000};
  public PhoneForm(){pocket.Tick+=AnimateTuck;DoubleBuffered=true;minute.Tick+=(s,e)=>{if(Visible&&phone)Invalidate(new Rectangle(26,12,88,30));};minute.Start();}
  protected override void Dispose(bool disposing){if(disposing){minute.Dispose();pocket.Dispose();}base.Dispose(disposing);}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ClassStyle|=0x20000;return p;}}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);if(!phone)return;
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   int w=ClientSize.Width,h=ClientSize.Height;
   using(var frame=new LinearGradientBrush(ClientRectangle,Color.FromArgb(227,166,193),Color.FromArgb(128,66,94),40f))g.FillRectangle(frame,ClientRectangle);
   using(var b=new SolidBrush(inkPhone))Round(g,b,3,3,w-6,h-6,37);
   using(var b=new SolidBrush(paperPhone))Round(g,b,9,9,w-18,h-18,32);
   using(var b=new SolidBrush(inkPhone)){
    Round(g,b,w/2-38,16,76,15,7);
    Round(g,b,w/2-53,h-22,106,4,2);
    using(var f=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString(DateTime.Now.ToString("HH:mm"),f,b,39,16);
    for(int i=0;i<4;i++)g.FillRectangle(b,w-93+i*4,27-i*2,3,3+i*2);
    using(var pen=new Pen(inkPhone,1.4f))g.DrawRectangle(pen,w-68,20,20,10);
    g.FillRectangle(b,w-66,22,15,6);g.FillRectangle(b,w-46,23,2,4);
   }
   using(var pen=new Pen(Color.FromArgb(236,215,226)))g.DrawLine(pen,22,98,w-22,98);
   using(var grip=new Pen(Color.FromArgb(166,94,126),2))for(int i=0;i<3;i++)g.DrawLine(grip,w-42+i*6,h-17,w-17,h-42+i*6);
   using(var b=new SolidBrush(Color.White))Round(g,b,21,h-121,w-42,63,22);
  }
  static void Round(Graphics g,Brush b,int x,int y,int w,int h,int r){
   using(var reg=Home.Rounded(w,h,r)){reg.Translate(x,y);g.FillRegion(b,reg);}
  }
 }
 void SetPhone(bool on){
  var f=ailyForm as PhoneForm;if(f==null)return;
  f.CancelTuck();var area=Screen.FromControl(f).WorkingArea;
  var old=f.Bounds;bool visible=f.Visible;
  f.Cursor=Cursors.Default;f.phone=on;f.Text=on?"日富美的手机 · 云堇":"日富美 · 飞书设置";
  f.FormBorderStyle=on?FormBorderStyle.None:FormBorderStyle.FixedSingle;
  f.ClientSize=on?new Size(Clip(life.PhoneWidth,330,area.Width),Clip(life.PhoneHeight,460,area.Height)):new Size(478,530);
  f.Region=on?Home.Rounded(f.Width,f.Height,41):null;
  if(visible&&!simulated.HasValue)f.Location=new Point(Clip(old.Left+old.Width/2-f.Width/2,area.Left,area.Right-f.Width),Clip(old.Top+old.Height/2-f.Height/2,area.Top,area.Bottom-f.Height));
  f.Invalidate();
 }
 void DragHeader(Control c){
  Point at=Point.Empty;
  c.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left&&ChatOpen){if(c==ailyForm&&ResizeSide(e.Location)!=0)return;at=new Point(Cursor.Position.X-ailyForm.Left,Cursor.Position.Y-ailyForm.Top);c.Capture=true;}};
  c.MouseMove+=(s,e)=>{if(c.Capture&&at!=Point.Empty&&e.Button==MouseButtons.Left&&ChatOpen){var pt=Cursor.Position;var work=Screen.FromPoint(pt).WorkingArea;ailyForm.Location=new Point(Clip(pt.X-at.X,work.Left,work.Right-ailyForm.Width),Clip(pt.Y-at.Y,work.Top,work.Bottom-ailyForm.Height));}};
  c.MouseUp+=(s,e)=>{at=Point.Empty;c.Capture=false;};c.MouseCaptureChanged+=(s,e)=>{if(!c.Capture)at=Point.Empty;};
 }
 class BubbleLabel:Label{
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(paperPhone);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   using(var b=new SolidBrush(BackColor))using(var path=new GraphicsPath()){int d=28;path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d-1,0,d,d,270,90);path.AddArc(Width-d-1,Height-d-1,d,d,0,90);path.AddArc(0,Height-d-1,d,d,90,90);path.CloseFigure();e.Graphics.FillPath(b,path);}
   base.OnPaint(e);
  }
 }
 class Blossom:Control{
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(Width/40f,Height/40f);g.FillEllipse(Brushes.Indigo,1,1,38,38);
   g.TranslateTransform(20,20);
   using(var b=new SolidBrush(Color.FromArgb(255,202,221)))for(int i=0;i<5;i++){g.FillEllipse(b,-4,-14,8,13);g.RotateTransform(72);}
   g.FillEllipse(Brushes.Gold,-3,-3,6,6);
  }
 }
 void PhoneLayout(){
  SetPhone(true);
  int h=ailyForm.ClientSize.Height;
  var close=GuideLink(ailyForm,"‹",25,49,35,PocketPhone);close.Font=new Font("Segoe UI",25,FontStyle.Bold,GraphicsUnit.Pixel);close.Height=38;close.BackColor=paperPhone;close.AccessibleName="收起手机";
  var icon=AddA(new Blossom{BackColor=paperPhone},64,46,42,42);DragHeader(icon);
  var name=AddA(new Label{Text="云堇",Font=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel),BackColor=paperPhone},115,43,159,27);DragHeader(name);
  var status=AddA(new Label{Text=agent.SignedIn?"飞书单聊":agent.Ready?"飞书 Aily":agent.HasApp?"飞书 · 待登录":"本机助手",BackColor=paperPhone,Font=new Font("Microsoft YaHei UI",12,GraphicsUnit.Pixel),ForeColor=Color.FromArgb(139,86,112),AutoEllipsis=true},116,71,179,21);DragHeader(status);
  GuideLink(ailyForm,"设置",302,51,64,delegate{if(!ailyBusy||waitingBot)BotView();}).BackColor=paperPhone;
  var pocketButton=AddA(new PocketButton(),330,47,40,40);pocketButton.Click+=(s,e)=>PocketPhone();
  int extra=agent.HasApp?0:31;
  stream=AddA(new Panel{AutoScroll=true,BackColor=paperPhone},19,104,354,h-234-extra);
  if(!agent.HasApp){
   GuideLink(ailyForm,"整理待办",45,h-154,121,()=>{if(!ailyBusy&&compose.TextLength==0){compose.Text="整理待办";SendChat();}});
   GuideLink(ailyForm,"专注进度",212,h-154,121,()=>{if(!ailyBusy&&compose.TextLength==0){compose.Text="专注进度";SendChat();}});
  }

  compose=AddA(new TextBox{Multiline=true,BorderStyle=BorderStyle.None,Text=draft,MaxLength=5000,AccessibleName="日富美发给云堇的消息",ForeColor=inkPhone},37,h-110,254,43);
  compose.TextChanged+=(s,e)=>{draft=compose.Text;if(compose.Focused)phoneTap=tNow+510;};
  compose.KeyPress+=(s,e)=>{if(!char.IsControl(e.KeyChar))phoneTap=tNow+510;};
  compose.KeyDown+=(s,e)=>{if(!e.Control&&!e.Alt&&((e.KeyCode>=Keys.A&&e.KeyCode<=Keys.Z)||e.KeyCode==Keys.Back||e.KeyCode==Keys.ProcessKey||e.KeyCode==Keys.Space))phoneTap=tNow+510;};
  compose.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&!e.Shift){e.SuppressKeyPress=true;SendChat();}};
  var send=AButton("发送",300,h-107,60,SendChat);send.Region=Home.Rounded(60,36,17);send.AccessibleName="发送消息";send.Paint+=(s,e)=>{e.Graphics.Clear(Color.White);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var b=new SolidBrush(send.BackColor)){e.Graphics.FillEllipse(b,0,0,35,35);e.Graphics.FillEllipse(b,24,0,35,35);e.Graphics.FillRectangle(b,17,0,25,35);}TextRenderer.DrawText(e.Graphics,"发送",send.Font,send.ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);};
  ailyState=AddA(new Label{ForeColor=Color.FromArgb(120,82,106),BackColor=paperPhone,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Microsoft YaHei UI",12,GraphicsUnit.Pixel),AutoEllipsis=true},24,h-57,344,34);
  foreach(Control c in ailyForm.Controls)c.Tag=c.Bounds;LayoutPhone();
  ailyState.Text=waitingBot?"正在等待云堇回复…":agent.Ready?"飞书 Aily":agent.SignedIn?"":agent.HasApp?"请在设置中登录飞书":"本机模式 · 仅查询桌宠记录";
 }
}
