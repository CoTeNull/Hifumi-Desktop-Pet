using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using Microsoft.Win32;
partial class Hifumi {
 class Speech:Form{
  public bool Clickable;
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=Clickable?0x08080080:0x080800a0;return p;}}
  public Speech(){FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;Opacity=.98;DoubleBuffered=true;Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(255,248,250);ForeColor=Color.FromArgb(89,44,66);}
  public void Line(string t){
   Text=t;var s=TextRenderer.MeasureText(t,Font,new Size(245,250),TextFormatFlags.WordBreak);
   Size=new Size(Math.Min(280,s.Width+32),Math.Min(215,s.Height+24));int w=Width,h=Height;
   using(var path=new GraphicsPath()){path.AddArc(0,0,26,26,180,90);path.AddArc(w-26,0,26,26,270,90);path.AddArc(w-26,h-26,26,26,0,90);path.AddArc(0,h-26,26,26,90,90);path.CloseFigure();var old=Region;Region=new Region(path);if(old!=null)old.Dispose();}Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(11,6,Width-22,Height-12),ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);}
 }
 void Say(string msg,bool alert=false){
  recent=msg;if(simulated.HasValue||life.Silent||covered||hidden&&!alert)return;
  if(!alert&&speech!=null&&speech.Visible&&clearAt-tNow>5600)return;
  said=tNow;clearAt=tNow+(alert?9500:4400);
  if(alert&&life.Sound)System.Media.SystemSounds.Asterisk.Play();
  if(hidden){tray.ShowBalloonTip(8000,life.Name,msg,ToolTipIcon.Info);return;}
  if(speech==null||speech.IsDisposed)speech=new Speech();speech.Line(msg);speech.TopMost=life.Pin;PlaceSpeech(Actual());speech.Show();
 }
 void HideSpeech(){if(speech!=null&&speech.Visible)speech.Hide();}
 void PlaceSpeech(Rectangle r){
  PositionResult(r);PositionCare(r);
  if(speech==null||tNow>=clearAt)return;
  int x=r.Left+(r.Width-speech.Width)/2,y=r.Top-speech.Height-7;
  if(y<area.Top){x=r.Left+r.Width/2<area.Left+area.Width/2?r.Right:r.Left-speech.Width;y=r.Top+10;}
  if(resultBubble!=null&&resultBubble.Visible){int above=resultBubble.Top-speech.Height-5;y=above>=area.Top?above:Math.Max(r.Bottom,resultBubble.Bottom)+5;}
  var pos=new Point(Clip(x,area.Left,area.Right-speech.Width),Clip(y,area.Top,area.Bottom-speech.Height));if(speech.Location!=pos)speech.Location=pos;
 }
 void OpenHome(int page=0,int reminder=0){if(home==null||home.IsDisposed)home=new Home(this);home.Page(page);home.Show();home.Activate();home.Pick(reminder);home.RefreshStatus();}
 class Home:Form{
  protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ClassStyle|=0x20000;return c;}}
  public static Region Rounded(int w,int h,int r){
   using(var path=new GraphicsPath()){int d=r*2;path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);path.CloseFigure();return new Region(path);}
  }
  public class Soft:Button{
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    Color color=BackColor;
    if(!Enabled)color=Color.FromArgb(237,232,236);
    else if(ClientRectangle.Contains(PointToClient(Cursor.Position)))color=ControlPaint.Dark(color,.04f);
    g.Clear(Parent.BackColor);
    using(var path=new GraphicsPath()){
     int d=20;
     path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d-1,0,d,d,270,90);
     path.AddArc(Width-d-1,Height-d-1,d,d,0,90);path.AddArc(0,Height-d-1,d,d,90,90);
     path.CloseFigure();
     using(var brush=new SolidBrush(color))g.FillPath(brush,path);
    }
    TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.Gray,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(6,5,Width-12,Height-10));
   }
  }
  protected override void OnPaintBackground(PaintEventArgs e){
   base.OnPaintBackground(e);
   using(var grad=new LinearGradientBrush(new Rectangle(0,0,Width,82),Color.FromArgb(253,231,237),Color.FromArgb(242,237,250),0f))e.Graphics.FillRectangle(grad,0,0,Width,82);
  }
  Point grab;
  void Grip(Control c){c.MouseDown+=(o,e)=>{grab=PointToClient(Cursor.Position);};c.MouseMove+=(o,e)=>{if(e.Button==MouseButtons.Left)Location=new Point(Cursor.Position.X-grab.X,Cursor.Position.Y-grab.Y);};}
  protected override bool ProcessCmdKey(ref Message m,Keys keys){if(keys==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,keys);}

  Hifumi p;Journal j;Panel page;Label stat,line,watch;Button pause,go;ListBox list;
  Color berry=Color.FromArgb(147,57,91),pink=Color.FromArgb(249,237,242),ink=Color.FromArgb(65,46,64);
  Button[] tabs=new Button[5];int current;
  public Home(Hifumi app){
   p=app;j=p.life;Text="日富美  /  陪伴小屋";StartPosition=FormStartPosition.CenterScreen;
   Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(255,251,252);ForeColor=ink;
   AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;ClientSize=new Size(484,548);
   DoubleBuffered=true;Region=Rounded(484,548,20);Controls.Add(new PictureBox{BackColor=Color.Transparent,Image=p.Sprite(12),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(16,12,68,68)});
   stat=LabelAt(92,14,382,32,"",13,true);line=LabelAt(94,46,374,30,"",9,false);line.ForeColor=berry;
   stat.Width=342;line.Width=342;stat.BackColor=line.BackColor=Color.Transparent;Grip(this);Grip(stat);Grip(line);Grip(Controls[0]);
   var exit=Btn(439,21,33,"×",()=>Close());exit.Region=Rounded(33,37,16);exit.Font=new Font("Segoe UI",15);exit.BackColor=Color.White;
   var captions=new[]{"陪伴","番茄钟","待办提醒","偏好设置","统计"};
   for(int k=0;k<5;k++){int i=k;tabs[k]=Btn(18+90*k,92,86,captions[k],()=>Page(i));}
   page=new Panel{Bounds=new Rectangle(18,144,448,395),BackColor=BackColor};Controls.Add(page);
   Page(0);RefreshStatus();
  }
  T Put<T>(T c,int x,int y,int w,int h) where T:Control{c.Bounds=new Rectangle(x,y,w,h);if(page==null)Controls.Add(c);else page.Controls.Add(c);return c;}
  Label LabelAt(int x,int y,int w,int h,string s,int size=10,bool bold=false){return Put(new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),AutoEllipsis=true},x,y,w,h);}
  Button Btn(int x,int y,int w,string s,Action action,bool active=false){
   var b=Put(new Soft{Text=s,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=active?berry:pink,ForeColor=active?Color.White:ink,UseVisualStyleBackColor=false},x,y,w,37);b.FlatAppearance.BorderSize=0;
   b.Click+=(o,e)=>{action();if(!IsDisposed)RefreshStatus();};return b;
  }
  NumericUpDown Num(int x,int y,int value,int min,int max,Action<int> change){
   var n=Put(new NumericUpDown{BorderStyle=BorderStyle.FixedSingle,ForeColor=ink,BackColor=Color.White,TextAlign=HorizontalAlignment.Center,Minimum=min,Maximum=max,Value=value},x,y,79,30);n.ValueChanged+=(s,e)=>{change((int)n.Value);p.Store();};return n;
  }
  sealed class ToggleSwitch : CheckBox {
   public ToggleSwitch(){DoubleBuffered=true;AutoSize=false;}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
    var accent=Checked?Color.FromArgb(154,57,93):Color.FromArgb(212,200,209);
    using(var pen=new Pen(accent,18)){
     pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,11,15,26,15);
    }
    g.FillEllipse(Brushes.White,Checked?19:4,8,14,14);
    TextRenderer.DrawText(g,Text,Font,new Rectangle(43,0,Width-44,Height),ForeColor,
     TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
   }
  }
  void Check(int x,int y,string t,bool on,Action<bool> fn){
   var c=Put(new ToggleSwitch{Text=t,AccessibleName=t,Checked=on,Cursor=Cursors.Hand,BackColor=BackColor,ForeColor=ink},x,y,213,30);c.CheckedChanged+=(s,e)=>{fn(c.Checked);p.Store();};
  }
  void Choice(int x,int y,int value,string[] items,Action<int> fn){
   var c=Put(new ComboBox{FlatStyle=FlatStyle.Flat,ForeColor=ink,BackColor=pink,DropDownStyle=ComboBoxStyle.DropDownList},x,y,197,30);c.Items.AddRange(items);c.SelectedIndex=value;c.SelectedIndexChanged+=(s,e)=>{fn(c.SelectedIndex);p.Store();};
  }
  public void RefreshStatus(){
   stat.Text=j.Name+"    ·    好感 "+j.Bond+"    金币 "+j.Coins;line.Text=p.recent;
   if(current==4&&usageTotal!=null&&!usageTotal.IsDisposed)RefreshUsage();
   if(current==0&&todayUsage!=null&&!todayUsage.IsDisposed){var d=p.Day(DateTime.Today,false);todayUsage.Text="今日  ·  约 "+d.Characters.ToString("N0")+" 字    电脑 "+Duration(d.ComputerMs);}
   if(current==0&&careLog!=null&&!careLog.IsDisposed)careLog.Text="上次喝水  "+LastCheck(j.LastDrink)+"      上次站立  "+LastCheck(j.LastStand);
   if(current==1&&watch!=null&&!watch.IsDisposed){
    bool idle=j.End==DateTime.MinValue;watch.Text=idle?j.Minutes.ToString("00")+":00":p.TimeText();
    go.Text=idle?"开始专注":j.Rest?"结束休息":"停止专注";pause.Enabled=!idle;pause.Text=j.Paused?"继续":"暂停";
    caption.Text=(idle?"准备好了吗？":j.Rest?"休息中":"专注中")+"    ·    累计完成 "+j.Completed+" 次";
   }
  }
  int weekOffset;
  Label todayUsage,usageTotal;
  Label[] historyDay=new Label[7],historyText=new Label[7],historyTime=new Label[7];
  Button older,newer;
  void UsagePage(){
   usageTotal=LabelAt(3,0,303,30,"",11,true);
   older=Btn(310,0,62,"上周",()=>{weekOffset++;RefreshUsage();});
   newer=Btn(380,0,62,"下周",()=>{if(weekOffset>0)weekOffset--;RefreshUsage();});
   LabelAt(10,42,108,25,"日期",9,true);
   LabelAt(145,42,128,25,"输入字数（估）",9,true);
   LabelAt(303,42,130,25,"电脑姿势时长",9,true);
   for(int i=0;i<7;i++){
    int y=70+30*i;
    historyDay[i]=LabelAt(10,y,130,28,"",10);
    historyText[i]=LabelAt(145,y,145,28,"",10,true);historyText[i].ForeColor=berry;
    historyTime[i]=LabelAt(303,y,136,28,"",10);
   }
   LabelAt(4,283,440,51,"按输入框新增字符估算，粘贴、输入法或不支持的应用可能影响结果。只存每日合计，站着和坐着用电脑都计时。",9).ForeColor=berry;
   Check(3,350,"每日统计",j.Statistics,v=>{p.fieldKey=null;j.Statistics=v;RefreshUsage();});
   Btn(224,344,218,"回到今天",()=>{weekOffset=0;RefreshUsage();});
  }
  void RefreshUsage(){
   var end=DateTime.Today.AddDays(-7*weekOffset);
   long sum=0,time=0;
   for(int i=0;i<7;i++){
    var date=end.AddDays(-i);var d=p.Day(date,false);
    historyDay[i].Text=date==DateTime.Today?"今天  "+date.ToString("MM/dd"):date.ToString("yyyy/MM/dd");
    historyText[i].Text=d.Characters.ToString("N0")+" 字";
    historyTime[i].Text=Duration(d.ComputerMs);
    sum+=d.Characters;time+=d.ComputerMs;
   }
   usageTotal.Text=!j.Statistics?"已暂停统计":!j.FollowTyping?"需开启输入焦点与打字联动":"7 天  "+sum.ToString("N0")+" 字   ·   "+Duration(time);
   newer.Enabled=weekOffset>0;older.Enabled=j.Days.Exists(d=>d.Date<end.AddDays(-6));
  }
  Label caption;
  public void Page(int index){
   current=index;while(page.Controls.Count>0)page.Controls[0].Dispose();
   for(int i=0;i<5;i++){tabs[i].BackColor=i==index?berry:pink;tabs[i].ForeColor=i==index?Color.White:ink;}
   if(index==0){
    LabelAt(3,0,430,30,"今天想一起做什么？",12,true);
    Btn(2,43,218,"喂曲奇   ·   3 金币",()=>{bool enough=j.Coins>=3;p.Snack();if(enough)Close();},true);
    Btn(230,43,216,"给我发条消息",()=>Act(3,new[]{"今天也一起加油哦！ (๑•̀ㅂ•́)و","刚才想说……能和你一起工作，真好 (〃▽〃)","宗次郎刚刚打了个小喷嚏！(｡･ω･｡)","模型又改了一版！这次尾巴会摇啦 (≧▽≦)"}[p.rng.Next(4)]));
    Btn(2,91,218,"看看宗次郎",()=>Act(2,"它刚才……好像在找你。"));Btn(230,91,216,"一起喝水",()=>Act(16,"嗯……慢慢喝。"));
    Btn(2,139,218,"抱枕小睡",()=>Act(15,"……就睡一小会儿。"));Btn(230,139,216,"恢复自动陪伴",()=>{if(p.edge!=0)p.Reset();p.fixedPose=-1;p.Store();p.Normal();p.until=p.tNow+250;p.Save();Close();});
    Btn(2,187,218,"一起伸懒腰",()=>Act(Stretch,"一起伸展一下吧……"));
    Btn(230,187,104,"喝水打卡",()=>p.CareChoice(1,true,DateTime.Now));Btn(342,187,104,"站立打卡",()=>p.CareChoice(2,true,DateTime.Now));
    careLog=LabelAt(3,229,442,28,"",9,true);careLog.ForeColor=berry;
    todayUsage=LabelAt(4,275,334,40,"",10,true);Btn(342,275,104,"查看统计",()=>Page(4));
    Btn(2,350,444,"隐藏小屋和桌宠   ·   双击托盘头像找回",()=>{Close();p.hidden=true;p.SyncVisibility();});
   }
   if(index==1){
    caption=LabelAt(12,10,420,34,"");caption.TextAlign=ContentAlignment.MiddleCenter;
    watch=LabelAt(12,48,420,90,"",44,true);watch.TextAlign=ContentAlignment.MiddleCenter;watch.ForeColor=berry;
    go=Btn(45,150,170,"开始专注",()=>{if(j.End==DateTime.MinValue)p.BeginFocus(false);else p.StopFocus();},true);
    pause=Btn(230,150,170,"暂停",()=>p.PauseFocus());
    LabelAt(46,222,105,32,"专注 / 分钟");Num(150,224,j.Minutes,1,180,v=>j.Minutes=v);
    LabelAt(46,266,105,32,"休息 / 分钟");Num(150,268,j.Break,1,60,v=>j.Break=v);
    LabelAt(46,313,392,63,"时长修改从下一段计时生效。\n专注时她会坐下陪你，结束后自动开始休息。",9);
   }
   if(index==2){
    var input=Put(new TextBox{BorderStyle=BorderStyle.FixedSingle,ForeColor=ink,MaxLength=70},2,4,337,32);
    var due=Put(new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd HH:mm",ShowCheckBox=true,Value=DateTime.Now.AddMinutes(30),Checked=false},2,43,255,30);
    LabelAt(268,41,178,30,"勾选以设置提醒时间",9);
    list=Put(new ListBox{BackColor=Color.FromArgb(253,243,248),ForeColor=ink,BorderStyle=BorderStyle.None,IntegralHeight=false,HorizontalScrollbar=true,ItemHeight=26},2,86,442,191);
    Action add=()=>{string t=input.Text.Trim();if(t==""){p.recent="请先写下要做的事。";return;}
     var target=due.Checked?new DateTime(due.Value.Year,due.Value.Month,due.Value.Day,due.Value.Hour,due.Value.Minute,0):DateTime.MinValue;
     if(due.Checked&&target<=DateTime.Now){p.recent="请选择未来的时间。";return;}
     j.Tasks.Add(new Todo{Title=t,Due=target});input.Clear();due.Checked=false;p.Store();Fill();list.SelectedIndex=j.Tasks.Count-1;};
    Btn(351,0,93,"添加",add,true);input.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;add();}};
    Btn(2,290,216,"完成 / 恢复",()=>{int i=list.SelectedIndex;if(i<0)return;p.Complete(j.Tasks[i]);Fill();list.SelectedIndex=i;},true);
    Btn(230,290,214,"删除所选",()=>{int i=list.SelectedIndex;if(i<0)return;j.Tasks.RemoveAt(i);p.Store();Fill();});
    LabelAt(2,340,444,44,"提醒需要桌宠在运行。退出期间错过的提醒会在下次打开时补发。",9);Fill();
   }
   if(index==4)UsagePage();
   if(index==3)Prefs();RefreshStatus();
  }
  void Act(int id,string msg){if(p.edge!=0)p.Reset();if(id==16||id==Stretch)p.PlayCare(id==16?1:2,true);else p.Flash(id,6200);Close();p.Say(msg);}
  void Fill(){list.Items.Clear();foreach(var t in j.Tasks)list.Items.Add((t.Done?"✓  ":"○  ")+(t.Due==DateTime.MinValue?"":t.Due.ToString("MM/dd HH:mm")+"   ")+t.Title);}
  const string runKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
  NumericUpDown water,chair;Label careLog;
  string LastCheck(DateTime d){return d==DateTime.MinValue?"还没打卡":d.ToString(d.Date==DateTime.Today?"HH:mm":"MM/dd HH:mm");}
  public void Pick(int id){if(id>0){var n=id==1?water:chair;n.Focus();n.Select(0,n.Text.Length);}}
  void Prefs(){
   LabelAt(3,0,62,31,"昵称",10,true);var name=Put(new TextBox{BorderStyle=BorderStyle.FixedSingle,ForeColor=ink,Text=j.Name,MaxLength=8},70,2,207,29);Btn(288,0,156,"保存昵称",()=>{if(name.Text.Trim().Length>0){j.Name=name.Text.Trim();p.Store();}},true);
   LabelAt(3,53,75,30,"喝水提醒");water=Num(85,55,j.Water,0,360,v=>{j.Water=v;j.Drink=DateTime.Now.AddMinutes(v);});
   LabelAt(224,53,78,30,"站立提醒");chair=Num(307,55,j.Chair,0,360,v=>{j.Chair=v;j.Stand=DateTime.Now.AddMinutes(v);});
   LabelAt(3,84,440,26,"以分钟为单位，填 0 关闭。专注期间推迟提醒。",9).ForeColor=berry;
   LabelAt(3,121,90,27,"活跃度",10,true);Choice(3,150,j.Activity,new[]{"安静","适中","活泼"},v=>{j.Activity=v;p.Normal();});
   LabelAt(224,121,90,27,"主动说话",10,true);Choice(224,150,j.Talk,new[]{"关闭","偶尔","经常"},v=>j.Talk=v);
   Check(3,194,"保持置顶",j.Pin,v=>{j.Pin=v;p.TopMost=v;});Check(223,194,"提醒音效",j.Sound,v=>j.Sound=v);
   Check(3,230,"全屏时隐藏",j.Full,v=>j.Full=v);Check(223,230,"免打扰",j.Silent,v=>{j.Silent=v;if(v)p.HideSpeech();p.RefreshResult();});
   Check(3,266,"鼠标穿透",j.Pass,v=>{j.Pass=v;p.ApplyPass();});
   bool auto=false;var simulatedPoint=p.simulated;if(!simulatedPoint.HasValue)using(var key=Registry.CurrentUser.OpenSubKey(runKey))if(key!=null)auto=key.GetValue("HifumiPet")!=null;
   Check(223,266,"开机自启",auto,v=>{try{using(var key=Registry.CurrentUser.CreateSubKey(runKey)){if(v)key.SetValue("HifumiPet","\""+Application.ExecutablePath+"\"");else key.DeleteValue("HifumiPet",false);}}catch{p.recent="开机自启设置未保存。";}});
   Check(3,299,"Codex 任务联动",j.LinkCodex,v=>{j.LinkCodex=v;p.ToggleLink();});Check(223,299,"平时单击也打开 Codex",j.AlwaysOpen,v=>j.AlwaysOpen=v);
   Check(3,331,"输入焦点与打字联动",j.FollowTyping,v=>{j.FollowTyping=v;p.Listen(v);});Check(223,331,"空闲时省电",j.Eco,v=>j.Eco=v);
   LabelAt(3,363,444,28,j.FollowTyping&&!p.listening&&p.Visible?"键盘联动不可用，可尝试重新启用。":(p.shortcut?"Ctrl + Alt + H 显隐":"右键托盘可找回设置")+"  ·  打字联动不读取按键内容",9).ForeColor=berry;
  }
 }
}
