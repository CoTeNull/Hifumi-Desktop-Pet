using System;
using System.Drawing;
using System.Windows.Forms;
partial class Hifumi {
 const int Sip=70,SeatSip=71,Stretch=72,SeatStretch=73;
 int careKind,careAction;
 long careStarted,careNext,careQuietUntil;
 bool manualCare,confirmedCare;
 const int CareDuration=5800;
 bool ConfirmingCare{get{return confirmedCare&&careAction!=0&&!sessionLocked&&tNow-careStarted<CareDuration;}}
 bool EdgeCare{get{return edge!=0&&ConfirmingCare&&!drag&&!dropped;}}
 DateTime careDue;
 CareCard careCard;
 static bool CareSprite(int id){return id>=Sip&&id<=SeatStretch;}
 static bool CareSeated(int id){return id==SeatSip||id==SeatStretch;}
 int CarePose {
  get{
   if(sessionLocked||careAction==0||tNow-careStarted>=CareDuration||dropped||drag)return -1;
   if(!confirmedCare&&(edge!=0||PhoneActive||Typing||Working||ailyBusy||asleep))return -1;
   return (careAction==1?Sip:Stretch)+(Seated?1:0);
  }
 }
 void PlayCare(int kind,bool manual=false,bool confirmed=false){
  if(ConfirmingCare&&!confirmed)return;
  confirmedCare=confirmed;
  manualCare=manual;
  careAction=kind;careStarted=tNow;careNext=tNow+45000;
 }
 int DueCare(DateTime now){
  if(sessionLocked)return 0;
  bool water=life.Water>0&&life.Drink!=DateTime.MinValue&&life.Drink<=now;
  bool stand=life.Chair>0&&life.Stand!=DateTime.MinValue&&life.Stand<=now;
  return water&&(!stand||life.Drink<=life.Stand)?1:stand?2:0;
 }
 string CareHint(int kind){
  bool water=kind==1;int interval=water?life.Water:life.Chair;
  DateTime last=water?life.LastDrink:life.LastStand,due=water?life.Drink:life.Stand;
  if(interval<=0)return "已关闭";
  if(due<=DateTime.Now)return "待确认";
  if(last.Date==DateTime.Today)return last.ToString("HH:mm")+(water?" 已喝水":" 已站立");
  return interval+" 分钟";
 }
 void CareChoice(int kind,bool confirm,DateTime now){
  bool water=kind==1;
  int interval=water?life.Water:life.Chair;
  if(confirm){
   if(water)life.LastDrink=now;else life.LastStand=now;
  }
  var due=now.AddMinutes(confirm?interval:5);
  if(water)life.Drink=due;else life.Stand=due;
  Store();careKind=careAction=0;
  if(confirm)PlayCare(kind,true,true);
  careQuietUntil=tNow+(confirm?CareDuration+350:1300);
  if(careCard!=null)careCard.Hide();
  recent=confirm?(water?"嗯……一起喝过水啦。":"活动一下，舒服多了吧。"):"好……五分钟后再叫你。";
  if(!simulated.HasValue){Say(recent);if(panel!=null)panel.Invalidate();}
 }
 bool CareAllowed{get{return !hidden&&!covered&&!life.Silent&&!IsFocusing&&!drag&&!down&&!dropped;}}
 void RefreshCare(DateTime now){
  int kind=DueCare(now);
  if(kind==0||!CareAllowed||tNow<careQuietUntil){
   if(careCard!=null)careCard.Hide();
   if(kind==0||life.Silent||IsFocusing||hidden||covered){
    careKind=0;if(!manualCare)careAction=0;
   }
   return;
  }
  var due=kind==1?life.Drink:life.Stand;
  bool first=kind!=careKind||careDue!=due;
  if(first){
   careKind=kind;careDue=due;careNext=0;
   if(!simulated.HasValue&&life.Sound)System.Media.SystemSounds.Asterisk.Play();
  }
  if(tNow>=careNext&&edge==0&&!asleep&&!Typing&&!Working&&!PhoneActive&&!ailyBusy)PlayCare(kind);
  if(simulated.HasValue)return;
  if(careCard==null||careCard.IsDisposed)careCard=new CareCard(this);
  if(first||!careCard.Visible)careCard.SetKind(kind);
  careCard.TopMost=life.Pin;PositionCare(Actual());
  if(!careCard.Visible)careCard.Show();
 }
 void PositionCare(Rectangle r){
  if(careCard==null||careCard.IsDisposed||careKind==0)return;
  if(down||hidden||covered||life.Silent||IsFocusing){if(careCard.Visible)careCard.Hide();return;}
  int w=careCard.Width,h=careCard.Height;
  int x=r.Left+r.Width/2<area.Left+area.Width/2?r.Right+9:r.Left-w-9;
  int y=r.Bottom-h-6;
  if(x<area.Left||x+w>area.Right){x=r.Left+(r.Width-w)/2;y=r.Top-h-8;}
  Rectangle next=new Rectangle(Clip(x,area.Left,area.Right-w),Clip(y,area.Top,area.Bottom-h),w,h);
  foreach(var other in new[]{resultBubble,speech}){
   if(other!=null&&other.Visible&&next.IntersectsWith(other.Bounds))
    next.Y=other.Top-h-6>=area.Top?other.Top-h-6:Math.Min(area.Bottom-h,other.Bottom+6);
  }
  if(careCard.Location!=next.Location)careCard.Location=next.Location;
 }
 static int CareTest(){
  Application.EnableVisualStyles();
  using(var p=new Hifumi(true))using(var sheet=new Bitmap(960,774))using(var g=Graphics.FromImage(sheet)){
   var now=new DateTime(2026,12,30,10,30,0);p.simulated=Point.Empty;p.previewTime=1000;
   p.life.Drink=p.life.Stand=now;p.life.Water=45;p.life.Chair=60;
   p.RefreshCare(now);if(p.careKind!=1||p.life.Drink!=now)return 221;
   p.previewTime+=120000;p.RefreshCare(now.AddMinutes(2));if(p.careKind!=1||p.life.LastDrink!=DateTime.MinValue)return 222;
   p.CareChoice(1,false,now);if(p.life.Drink!=now.AddMinutes(5)||p.life.LastDrink!=DateTime.MinValue||p.DueCare(now)!=2)return 223;
   p.CareChoice(2,true,now);if(p.life.Stand!=now.AddMinutes(60)||p.life.LastStand!=now)return 224;
   p.life.Silent=true;p.RefreshCare(now.AddMinutes(6));if(p.careKind!=0)return 225;
   p.life.Silent=false;p.life.End=now.AddMinutes(25);p.RefreshCare(now.AddMinutes(6));if(p.careKind!=0)return 226;
   p.life.End=DateTime.MinValue;p.previewTime+=7000;
   using(var buffer=new System.IO.MemoryStream()){xml.Serialize(buffer,p.life);buffer.Position=0;p.life=(Journal)xml.Deserialize(buffer);}
   p.RefreshCare(now.AddMinutes(6));if(p.careKind!=1||p.life.LastStand!=now)return 227;
   p.CareChoice(1,true,now.AddMinutes(6));if(p.life.Drink!=now.AddMinutes(51)||p.life.LastDrink!=now.AddMinutes(6))return 228;
   g.Clear(Color.LavenderBlush);
   using(var card=new CareCard(p)){
    card.Location=new Point(-12000,-12000);card.Show();
    for(int kind=1;kind<=2;kind++){
     card.SetKind(kind);card.Refresh();
     using(var shot=new Bitmap(card.Width,card.Height)){card.DrawToBitmap(shot,card.ClientRectangle);g.DrawImageUnscaled(shot,155+(kind-1)*340,634);}

     for(int k=0;k<2;k++)for(int sit=0;sit<2;sit++){
      p.style=k;p.life.ShakeSit=sit==1;p.previous=-1;p.scale=2;
      p.life.Drink=p.life.Stand=now;p.CareChoice(kind,true,now);
      p.life.FollowTyping=true;p.typingUntil=p.tNow+2000;
      p.previewTime+=700;p.RefreshCare(now);
      if(p.careKind!=0||!p.ConfirmingCare)return 233;
      if(p.DisplayPose!=Sip+2*(kind-1)+sit)return 229;
      Rectangle r;using(var frame=p.Frame(out r))g.DrawImageUnscaled(frame,(kind-1)*480+sit*240+8,k*310+20);
      p.previewTime+=5000;p.RefreshCare(now);
      if(p.DisplayPose!=Sip+2*(kind-1)+sit)return 234;
      p.previewTime+=200;if(CareSprite(p.DisplayPose)||p.Seated!=(sit==1))return 235;
      p.previewTime+=500;p.RefreshCare(now);if(p.careKind!=3-kind)return 236;
      p.CareChoice(3-kind,false,now);if(CareSprite(p.DisplayPose))return 237;
     }
    }
   }
   p.edge=2;p.CareChoice(1,true,now);
   Rectangle bounds,screen=p.area;using(var f=p.Frame(out bounds))if(bounds.Height!=p.H||bounds.Right>screen.Right)return 238;
   p.previewTime+=6000;if(p.EdgeCare||p.edge!=2)return 239;p.edge=0;
   sheet.Save("work/care336.png",System.Drawing.Imaging.ImageFormat.Png);
   p.previewTime+=7000;if(p.DisplayPose!=18)return 230;
   p.PlayCare(1,true);p.previewTime+=500;p.RefreshCare(now.AddMinutes(7));if(p.DisplayPose!=SeatSip)return 231;
   p.life.Chair=0;p.life.Water=0;if(p.DueCare(now.AddDays(1))!=0)return 232;
  }
  return 0;
 }
 class CareCard:Form{
  Hifumi ownerPet;int kind;
  Label title,sub;Button yes,later;
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
  public CareCard(Hifumi pet){
   ownerPet=pet;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
   ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
   ClientSize=new Size(276,126);Region=Home.Rounded(276,126,19);
   BackColor=Color.FromArgb(255,249,251);ForeColor=Color.FromArgb(71,42,62);
   Font=new Font("Microsoft YaHei UI",13,GraphicsUnit.Pixel);
   title=new Label{Bounds=new Rectangle(16,12,250,27),Font=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel),TextAlign=ContentAlignment.MiddleLeft};
   sub=new Label{Bounds=new Rectangle(17,40,248,25),ForeColor=Color.FromArgb(126,91,110),TextAlign=ContentAlignment.MiddleLeft};
   yes=new Home.Soft{Bounds=new Rectangle(15,75,115,36),ForeColor=Color.White,Cursor=Cursors.Hand};
   later=new Home.Soft{Bounds=new Rectangle(138,75,123,36),Text="5 分钟后提醒",BackColor=Color.FromArgb(246,231,238),Cursor=Cursors.Hand};
   Controls.AddRange(new Control[]{title,sub,yes,later});
   yes.Click+=(s,e)=>Respond(true);later.Click+=(s,e)=>Respond(false);
  }
  void Respond(bool confirm){
   var now=DateTime.Now;
   if(Visible&&ownerPet.DueCare(now)==kind)ownerPet.CareChoice(kind,confirm,now);
  }
  public void SetKind(int id){
   kind=id;bool water=id==1;var j=ownerPet.life;
   var last=water?j.LastDrink:j.LastStand;
   title.Text=water?"喝口水吧……我也一起。":"起来伸个懒腰，好吗？";
   sub.Text=(water?"喝水":"站立")+"  ·  "+(last==DateTime.MinValue?"还没有确认记录":"上次确认 "+last.ToString(last.Date==DateTime.Today?"HH:mm":"MM/dd HH:mm"));
   yes.Text=water?"喝过了":"已站立";
   yes.BackColor=water?Color.FromArgb(36,119,111):Color.FromArgb(153,58,92);
  }
 }
}
