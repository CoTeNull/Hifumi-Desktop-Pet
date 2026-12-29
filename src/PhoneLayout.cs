using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
partial class Hifumi {
 partial class Agent {
  public List<ChatItem> Recent(){
   if(!SignedIn||!Valid(conversation)||!conversation.StartsWith("oc_"))throw new ApplicationException("请在设置中登录飞书。");
   var data=Retry("同步最近消息",()=>Request("im/v1/messages?container_id_type=chat&container_id="+conversation+"&sort_type=ByCreateTimeDesc&page_size=5&card_msg_content_type=user_card_content",null,true));
   var list=new List<ChatItem>();
   foreach(object o in Get(data,"items") as System.Collections.IList??new object[0]){
    var m=o as Map;var sender=Get(m,"sender") as Map;
    if(S(m,"chat_id")!=conversation||S(m,"deleted")=="True")continue;
    bool mine=S(sender,"sender_type")=="user";
    if(!mine&&(S(sender,"sender_type")!="app"||(S(sender,"id")!=app&&S(sender,"id")!=botId)))continue;
    string text="";
    try{text=Text(new JavaScriptSerializer().Deserialize<Map>(S(Get(m,"body") as Map,"content")));}catch(ArgumentException){}
    if(string.IsNullOrWhiteSpace(text))text="〔卡片或附件，请在飞书查看〕";
    long ms;string stamp=" ";
    if(long.TryParse(S(m,"create_time"),out ms)&&ms>0&&ms<253402300799999L){
     var dt=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(ms).ToLocalTime();
     stamp=dt.ToString(dt.Date==DateTime.Today?"HH:mm":"MM/dd HH:mm");
    }
    list.Insert(0,new ChatItem{mine=mine,text=text,stamp=stamp});
    if(list.Count==5)break;
   }
   return list;
  }
 }
 int historyVersion;bool fetching;bool historyUnavailable;
 void RecentChat(){
  if(simulated.HasValue||!ChatOpen||!agent.SignedIn||!Agent.Valid(agent.conversation)||agent.questionId!=""||ailyBusy||fetching)return;
  var a=agent;int version=historyVersion;fetching=true;historyUnavailable=false;
  if(messages.Count==0){ailyState.Text="正在同步最近消息…";DrawChat();}
  ThreadPool.QueueUserWorkItem(delegate{
   List<ChatItem> records=null;try{records=a.Recent();}catch(Exception){}
   OnUI(delegate{
    fetching=false;
    if(a!=agent||version!=historyVersion||ailyBusy||!ChatOpen)return;
    historyUnavailable=records==null;if(records!=null){messages.Clear();messages.AddRange(records);ailyState.Text=a.Renewable?"":a.LoginStatus;}
    else ailyState.Text=a.SignedIn?"最近消息未同步，请稍后重新打开。":"请在设置中重新登录飞书。";
    DrawChat();ScrollChat();
   });
  });
 }
 float chatZoom=1;
 int Px(int n){return (int)Math.Round(n*chatZoom);}
 void LayoutPhone(){
  if(!ChatOpen||compose==null||compose.IsDisposed)return;
  int w=ailyForm.ClientSize.Width,h=ailyForm.ClientSize.Height;
  int extra=agent.HasApp?0:31;
  chatZoom=(float)Math.Max(.86,Math.Min(1.65,.72*w/392.0+.28*h/674.0));
  foreach(Control c in ailyForm.Controls){
   var origin=c.Tag as Rectangle?;if(!origin.HasValue)continue;
   var r=origin.Value;
   if(c==stream)c.Bounds=new Rectangle(19,104,w-38,h-234-extra);
   else if(c==compose)c.Bounds=new Rectangle(37,h-112,w-138,47);
   else if(c==ailyState)c.Bounds=new Rectangle(24,h-57,w-48,34);
   else if(c is PocketButton){c.Location=new Point(w-62,47);continue;}
   else if(c is Button)c.Location=new Point(w-92,h-107);
   else if(r.X==302)c.Bounds=new Rectangle(w-122,49,58,36);
   else if(r.X==115)c.Bounds=new Rectangle(115,40,w-240,31);else if(r.X==116)c.Bounds=new Rectangle(116,72,w-240,23);
   else if(r.Y>105)c.Location=new Point((int)(r.X*w/392.0),h-154);
   float baseSize=c==ailyState?12:r.X==115?18:r.X==116?12:c is Button?14:15;
   if(c is Label&&r.X==25)continue;
   float size=(float)Math.Round(Math.Min(c==compose||c==stream?25:baseSize*1.18,baseSize*chatZoom));
   if(c.Font.Size!=size)c.Font=new Font("Microsoft YaHei UI",size,c.Font.Style,GraphicsUnit.Pixel);
  }
  DrawChat();compose.ScrollToCaret();ailyForm.Invalidate();
 }
 int ResizeSide(Point p){
  int w=ailyForm.Width,h=ailyForm.Height;
  bool x=p.X<12||p.X>w-13,y=p.Y<12||p.Y>h-13;
  bool corner=(p.X<36||p.X>w-36)&&(p.Y<36||p.Y>h-36);
  return ((x||corner)?(p.X<w/2?1:2):0)|((y||corner)?(p.Y<h/2?4:8):0);
 }
 void EnablePhoneResize(PhoneForm f){
  int side=0;Point start=Point.Empty;Rectangle before=Rectangle.Empty;
  f.MouseDown+=(s,e)=>{if(f.phone&&e.Button==MouseButtons.Left){side=ResizeSide(e.Location);if(side!=0){before=f.Bounds;start=Cursor.Position;f.Capture=true;}}};
  f.MouseMove+=(s,e)=>{
   if(!f.phone)return;
   if(side==0){int a=ResizeSide(e.Location);f.Cursor=a==0?Cursors.Default:a<=2?Cursors.SizeWE:a==4||a==8?Cursors.SizeNS:a==5||a==10?Cursors.SizeNWSE:Cursors.SizeNESW;return;}
   var area=Screen.FromRectangle(before).WorkingArea;
   int dx=Cursor.Position.X-start.X,dy=Cursor.Position.Y-start.Y;
   int w=Clip(before.Width+((side&1)!=0?-dx:(side&2)!=0?dx:0),330,Math.Min(780,area.Width));
   int h=Clip(before.Height+((side&4)!=0?-dy:(side&8)!=0?dy:0),460,Math.Min(1200,area.Height));
   if(w==f.Width&&h==f.Height)return;
   f.SuspendLayout();
   f.Bounds=new Rectangle(Clip((side&1)!=0?before.Right-w:before.X,area.Left,area.Right-w),Clip((side&4)!=0?before.Bottom-h:before.Y,area.Top,area.Bottom-h),w,h);
   f.Region=Home.Rounded(w,h,41);LayoutPhone();f.ResumeLayout(true);
   life.PhoneWidth=w;life.PhoneHeight=h;
  };
  f.MouseCaptureChanged+=(s,e)=>{if(side!=0&&!f.Capture){side=0;Store();}};
  f.MouseUp+=(s,e)=>{if(side!=0){side=0;Store();}};
 }
}
