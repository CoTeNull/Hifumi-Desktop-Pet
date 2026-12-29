using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
partial class Hifumi {
 System.Windows.Forms.Timer tapDelay;
 void CancelTap(){if(tapDelay!=null){tapDelay.Dispose();tapDelay=null;}}
 void PetClick(){
  if(tapDelay!=null){CancelTap();OpenAily();return;}
  bool open=ClickCodex;if(!open)Tap();
  tapDelay=new System.Windows.Forms.Timer{Interval=SystemInformation.DoubleClickTime};
  tapDelay.Tick+=(s,e)=>{CancelTap();if(open&&!down&&!drag&&ClickCodex)OpenCodex();};tapDelay.Start();
 }
 class ChatItem { public bool mine; public string text;public string stamp; }
 readonly List<ChatItem> messages=new List<ChatItem>();
 Panel stream; TextBox compose; string draft="";
 bool ChatOpen{get{return stream!=null&&!stream.IsDisposed;}}
 bool chatFirst;
 void MarkChatRead(){unread=0;ailyNotice=0;chatFirst=false;RefreshResult();}
 void AddMessage(bool mine,string text){
  historyVersion++;
  messages.Add(new ChatItem{mine=mine,text=text,stamp=DateTime.Now.ToString("HH:mm")});
  if(messages.Count>(agent.SignedIn?5:60))messages.RemoveAt(0);
  if(ChatOpen)DrawChat();
 }
 void DrawChat(){
  stream.SuspendLayout();stream.AutoScrollPosition=Point.Empty;
  while(stream.Controls.Count>0)stream.Controls[0].Dispose();
  int y=9;string stamp="";int right=stream.ClientSize.Width-20-Px(41),left=Px(41);
  Action<bool,string> add=(mine,text)=>{
   if(stamp!=""){
    Control av=mine?(Control)new PictureBox{Image=Sprite(12),SizeMode=PictureBoxSizeMode.Zoom}:new Blossom();av.Bounds=new Rectangle(mine?right+Px(6):2,y+2,Px(33),Px(33));stream.Controls.Add(av);
    var title=new Label{Text=mine?stamp+"   日富美":"云堇   "+stamp,Font=new Font("Microsoft YaHei UI",Px(12),GraphicsUnit.Pixel),ForeColor=Color.FromArgb(132,88,110),TextAlign=mine?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft,Bounds=new Rectangle(left,y,right-left,Px(19))};stream.Controls.Add(title);y+=Px(22);
   }
   var c=new BubbleLabel{AutoSize=true,MaximumSize=new Size(Math.Max(140,right-left),0),UseMnemonic=false,Padding=new Padding(Px(14),Px(10),Px(14),Px(10)),Text=text,
    BackColor=mine?Color.FromArgb(148,58,94):Color.White,ForeColor=mine?Color.White:Color.FromArgb(59,41,62)};
   stream.Controls.Add(c);c.Location=new Point(mine?right-c.PreferredWidth:left,y);
   c.Size=c.PreferredSize;y+=c.Height+Px(12);
  };
  if(messages.Count==0&&(fetching||historyUnavailable&&agent.SignedIn)){}else if(messages.Count==0&&agent.SignedIn&&agent.questionId!="")add(false,"正在恢复上一条对话…");else if(messages.Count==0)add(false,agent.SignedIn?"日富美与云堇的对话\n消息将发往「"+agent.botName+"」。":agent.HasApp&&!agent.Ready?"请先在右上角「设置」里点击「登录飞书」，授权后可以在这里发消息。":agent.Ready?"那个……今天想让我帮什么忙？":"那个……要一起看看待办吗？\n我可以整理待办，也能汇总你的专注进度。");
  foreach(var item in messages){stamp=item.stamp;add(item.mine,item.text);}
  stream.AutoScrollMinSize=new Size(0,y);stream.ResumeLayout(true);ScrollChat();if(stream.IsHandleCreated)stream.BeginInvoke(new Action(ScrollChat));
 }
 void ScrollChat(){if(ChatOpen)stream.AutoScrollPosition=new Point(0,stream.AutoScrollMinSize.Height);}
 string LocalReply(string text){
  if(text.Contains("待办")||text.Contains("任务")){
   var list=life.Tasks.FindAll(t=>!t.Done);
   list.Sort((a,b)=>(a.Due==DateTime.MinValue?DateTime.MaxValue:a.Due).CompareTo(b.Due==DateTime.MinValue?DateTime.MaxValue:b.Due));
   if(list.Count==0)return "桌宠里没有未完成的待办啦。可以去陪伴小屋添加。";
   var lines=new List<string>();int i=0;
   foreach(var t in list)lines.Add((++i)+" · "+t.Title+(t.Due==DateTime.MinValue?"":"  "+t.Due.ToString("MM/dd HH:mm")));
   return "还有 "+list.Count+" 件待办，按到期时间排好啦。\n\n"+string.Join("\n",lines);
  }
  if(text.Contains("专注")||text.Contains("番茄"))return "累计完成 "+life.Completed+" 次专注。"+(life.End==DateTime.MinValue?"下一轮是 "+life.Minutes+" 分钟。":(life.Paused?"已暂停 · ":life.Rest?"休息中 · ":"专注中 · ")+TimeText());
  return "现在是本机模式，我能查「待办」和「专注」。MaoMaoClaw 还未接通，这条消息没有发到飞书。";
 }
 void SendChat(){
  if(ailyBusy||inboxBusy||agent.pending!=""){ailyState.Text="请稍等，上一条任务还在处理。";return;}
  string text=compose.Text.Trim();if(text=="")return;
  if(agent.HasApp&&!agent.Ready){
   if(!agent.SignedIn){ailyState.Text="请先登录飞书，输入内容会保留。";return;}
   if(agent.questionId!=""){ailyState.Text="请在飞书设置里查回复或结束等待。";return;}
   compose.Clear();AddMessage(true,text);StartBot(false,text);return;
  }
  compose.Clear();AddMessage(true,text);
  if(agent.Ready){RunAgent(agent,text,false);return;}
  ailyBusy=true;ailyState.Text="正在查看本机记录…";
  var delay=new System.Windows.Forms.Timer{Interval=850};
  delay.Tick+=(s,e)=>{delay.Dispose();ailyBusy=false;if(ailyForm.IsDisposed)return;ailyState.Text="本机模式 · 未发送到飞书";Receive(LocalReply(text));};
  delay.Start();
 }
 void ChatView(){
  while(ailyForm.Controls.Count>0)ailyForm.Controls[0].Dispose();
  PhoneLayout();
 }
}
