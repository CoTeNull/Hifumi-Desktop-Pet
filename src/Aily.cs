using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Net;
using System.Threading;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;
partial class Hifumi {
 static readonly string ailyPath=Path.Combine(Path.GetDirectoryName(cfg),"aily.bin");
 class Agent {
  public string app="",secret="",id="",table="",book="",session="",pending="";
  public List<string> seen=new List<string>();
  public bool Ready{get{return Valid(app)&&Valid(id)&&secret.Length>0;}}
  public static bool Valid(string s){return s!=null&&Regex.IsMatch(s,@"\A[A-Za-z0-9_-]{1,180}\z");}
  public void Save(){
   Directory.CreateDirectory(Path.GetDirectoryName(ailyPath));
   var data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
   File.WriteAllBytes(ailyPath,ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser));
  }
  public static Agent Load(){
   var data=ProtectedData.Unprotect(File.ReadAllBytes(ailyPath),null,DataProtectionScope.CurrentUser);
   return new JavaScriptSerializer().Deserialize<Agent>(Encoding.UTF8.GetString(data));
  }
  public static object Get(Map m,string k){object v;return m!=null&&m.TryGetValue(k,out v)?v:null;}
  public static string S(Map m,string k){return Convert.ToString(Get(m,k));}
  public static string Text(object v){
   if(v is string)return (string)v;
   if(v is object[]){var parts=new List<string>();foreach(var x in (object[])v){string t=Text(x);if(t!="")parts.Add(t);}return string.Join("\n",parts);}
   var m=v as Map;if(m!=null)foreach(var k in new[]{"text","content","answer","message","assistant_message","output","value"}){var t=Text(Get(m,k));if(t!="")return t;}
   return "";
  }
  [ScriptIgnore]public Func<string,object,Map> fake;
  string token="";DateTime expires;
  Map Request(string path,object body){
   if(fake!=null)return fake(path,body);
   var js=new JavaScriptSerializer();
   var req=(HttpWebRequest)WebRequest.Create("https://open.feishu.cn/open-apis/"+path);
   req.Method=body==null?"GET":"POST";req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=18000;
   if(!path.StartsWith("auth/"))req.Headers["Authorization"]="Bearer "+token;
   if(body!=null){
    req.ContentType="application/json; charset=utf-8";var bytes=Encoding.UTF8.GetBytes(js.Serialize(body));
    using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
   }
   WebResponse resp;
   try{resp=req.GetResponse();}catch(WebException ex){if(ex.Response==null)throw;resp=ex.Response;}
   using(resp)using(var rd=new StreamReader(resp.GetResponseStream(),Encoding.UTF8)){
    var m=js.Deserialize<Map>(rd.ReadToEnd());string code=S(m,"code");
    if(code!="0")throw new ApplicationException("飞书返回 "+code+"  "+(code=="10006"?"请开启 OpenAPI 渠道":code=="10007"?"检查应用可用范围":code=="10008"?"请联系租户管理员开通 OpenAPI":"请检查权限、凭证及接口配置"));
    return Get(m,"data") as Map??m;
   }
  }
  void Auth(){
   if(expires>DateTime.UtcNow)return;
   var m=Request("auth/v3/tenant_access_token/internal",new{app_id=app,app_secret=secret});
   token=S(m,"tenant_access_token");if(token=="")throw new ApplicationException("应用认证失败");
   expires=DateTime.UtcNow.AddSeconds(Math.Max(0,Convert.ToInt32(Get(m,"expire"))-120));
  }
  string Root{get{return "aily/v1/agents/"+id+"/";}}
  public void Connect(){
   Auth();if(Valid(session))return;
   var m=Request(Root+"sessions",new{name="日富美 · 桌面会话"});
   session=S(m,"session_id");if(session=="")session=S(Get(m,"session") as Map,"session_id");
   if(!Valid(session))throw new ApplicationException("未获得会话 ID，请检查智能体类型");
  }
  public void Send(string input){
   Connect();
   if(Valid(pending))throw new ApplicationException("请先查询上一轮结果");
   var m=Request(Root+"sessions/"+session+"/runs",new{stream=false,user_message=new{content=new[]{new{type="text",text=input}}}});
   pending=S(m,"agent_chat_id");if(pending=="")pending=S(Get(m,"agent_chat") as Map,"agent_chat_id");
   if(!Valid(pending))throw new ApplicationException("未返回对话 ID，请在飞书核对执行情况，避免重复提交");
  }
  public string Read(){
   Auth();if(!Valid(pending))throw new ApplicationException("没有待查询的任务");
   var data=Request(Root+"agent_chats/"+pending,null);
   var m=Get(data,"agent_chat") as Map??data;
   switch(S(m,"status").ToLowerInvariant()){
    case "completed":pending="";var t=Text(m);return t==""?"已完成，结果不含可展示的文本。":t;
    case "failed":case "cancelled":case "canceled":pending="";throw new ApplicationException("本轮失败或已取消，请在飞书核对。");
    default:return null;
   }
  }
  public List<string> Inbox(){
   Auth();
   var m=Request("bitable/v1/apps/"+book+"/tables/"+table+"/records/search?page_size=50",new{field_names=new[]{"消息"},sort=new[]{new{field_name="创建时间",desc=true}}});
   var results=new List<string>();var items=Get(m,"items") as object[]??new object[0];
   for(int i=items.Length-1;i>=0;i--){
    var row=items[i] as Map;string key=S(row,"record_id");var msg=Text(Get(Get(row,"fields") as Map,"消息"));
    if(key==""||seen.Contains(key)||string.IsNullOrWhiteSpace(msg))continue;
    seen.Add(key);results.Add(msg);
   }
   if(seen.Count>200)seen.RemoveRange(0,seen.Count-200);
   return results;
  }
 }
 Agent agent=new Agent();
 Form ailyForm;TextBox transcript;Label ailyState;
 bool ailyBusy,inboxBusy;long ailyNotice,nextInbox;
 int unread;string log="",inboxStatus="";
 string AilyHint{get{return unread>0?unread+" 条新消息":ailyBusy?"正在处理":agent.Ready?"打开对话":"连接智能体";}}
 void LoadAily(){try{if(File.Exists(ailyPath))agent=Agent.Load();}catch{inboxStatus="本机配置无法解密，请重新连接";}}
 void Log(string who,string text){
  log+=who+"    "+DateTime.Now.ToString("HH:mm")+"\r\n"+text.Replace("\r\n","\n").Replace("\n","\r\n")+"\r\n\r\n";
  if(log.Length>60000)log=log.Substring(log.Length-50000);
  if(transcript!=null&&!transcript.IsDisposed){transcript.Text=log;transcript.SelectionStart=log.Length;transcript.ScrollToCaret();}
 }
 void Receive(string text){
  Log("飞书 Aily",text);
  if(ailyForm!=null&&ailyForm.Visible&&ailyForm.ContainsFocus&&transcript!=null&&!transcript.IsDisposed)return;
  unread++;
  if(!life.Silent&&!covered){ailyNotice=tNow+9500;Say("飞书有新消息……点我查看。",true);}
 }
 void OnUI(Action fn){try{BeginInvoke(fn);}catch(InvalidOperationException){}}
 static string Failure(Exception e){return e is ApplicationException?e.Message:e is WebException?"连接飞书超时或网络不可用，请检查网络。":"请检查飞书接口配置或本机凭证存储。";}
 void PollAily(){
  if(!agent.Ready||!Agent.Valid(agent.book)||!Agent.Valid(agent.table)||inboxBusy||ailyBusy||tNow<nextInbox)return;
  var a=agent;inboxBusy=true;nextInbox=tNow+30000;
  ThreadPool.QueueUserWorkItem(delegate{
   try{var messages=a.Inbox();if(messages.Count>0)a.Save();OnUI(delegate{
    inboxBusy=false;if(a!=agent)return;inboxStatus="收件箱已同步";
    if(ailyState!=null&&!ailyState.IsDisposed)ailyState.Text=inboxStatus;
    if(messages.Count>0)Receive(string.Join("\r\n────────\r\n",messages));
   });}catch(Exception ex){OnUI(delegate{inboxBusy=false;inboxStatus="收件箱 · "+Failure(ex);if(ailyState!=null&&!ailyState.IsDisposed)ailyState.Text=inboxStatus;});}
  });
 }
 void RunAgent(Agent a,string input,bool connect){
  if(ailyBusy||inboxBusy){ailyState.Text="正在同步，请稍后重试";return;}
  ailyBusy=true;ailyState.Text=connect?"正在连接…":"智能体正在处理…";
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    a.Connect();
    if(connect){
     a.Save();OnUI(delegate{ailyBusy=false;agent=a;log="";unread=0;nextInbox=0;ChatView();});return;
    }
    if(input!=null){a.Send(input);a.Save();}
    for(int i=0;i<60;i++){
     if(i>0||input!=null)Thread.Sleep(i==0?1500:3000);
     var reply=a.Read();if(reply==null)continue;
     a.Save();OnUI(delegate{ailyBusy=false;ailyState.Text="已完成";Receive(reply);});return;
    }
    throw new ApplicationException("仍在处理，稍后请点「查结果」，无需重发。");
   }catch(Exception ex){
    if(!connect)try{a.Save();}catch{}
    OnUI(delegate{ailyBusy=false;ailyState.Text=Failure(ex);if(!connect)Log("提示",Failure(ex));});
   }
  });
 }
 T AddA<T>(T c,int x,int y,int w,int h) where T:Control{
  c.Bounds=new Rectangle(x,y,w,h);ailyForm.Controls.Add(c);return c;
 }
 Button AButton(string title,int x,int y,int w,Action fn){
  var b=AddA(new Button{Text=title,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(143,55,90),ForeColor=Color.White,Cursor=Cursors.Hand},x,y,w,36);
  b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>fn();return b;
 }
 void OpenAily(){
  ailyNotice=0;unread=0;HideSpeech();
  if(ailyForm==null||ailyForm.IsDisposed){
   ailyForm=new Form{Text="日富美   /   飞书 Aily",Font=new Font("Microsoft YaHei UI",10,FontStyle.Regular,GraphicsUnit.Pixel),StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(478,530),BackColor=Color.FromArgb(255,248,250),ForeColor=Color.FromArgb(74,41,66),FormBorderStyle=FormBorderStyle.FixedSingle,MaximizeBox=false,TopMost=life.Pin,AutoScaleMode=AutoScaleMode.None};
   ailyForm.Font=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
   ailyForm.FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;ailyForm.Hide();}};
   ailyForm.Activated+=(s,e)=>{unread=0;ailyNotice=0;};
   if(agent.Ready)ChatView();else ConfigView();
  }
  ailyForm.Show();ailyForm.Activate();
 }
 void HeaderA(string title){
  while(ailyForm.Controls.Count>0)ailyForm.Controls[0].Dispose();
  AddA(new Label{Text=title,Font=new Font("Microsoft YaHei UI",21,FontStyle.Bold,GraphicsUnit.Pixel)},21,17,title=="飞书 Aily"?116:265,36);
  ailyState=AddA(new Label{Text=inboxStatus},22,473,435,55);
 }
 const string AilyDocs="https://aily.feishu.cn/hc/1u7kleqg_t973w36g";
 static LinkLabel GuideLink(Control owner,string title,int x,int y,int width,Action click){
  var link=new LinkLabel{Text=title,Bounds=new Rectangle(x,y,width,29),TextAlign=ContentAlignment.MiddleCenter,LinkColor=Color.FromArgb(132,49,86),LinkBehavior=LinkBehavior.HoverUnderline};
  link.LinkClicked+=(s,e)=>click();owner.Controls.Add(link);return link;
 }
 static void BrowseGuide(string url){
  try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}
  catch{MessageBox.Show("请在浏览器中打开 "+url,"飞书帮助");}
 }
 static Form MakeGuide(){
  var f=new Form{Text="日富美  /  飞书 Aily 操作手册",ClientSize=new Size(600,510),MinimumSize=new Size(610,380),StartPosition=FormStartPosition.CenterParent,Font=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel),BackColor=Color.FromArgb(255,248,250),ShowInTaskbar=false,MinimizeBox=false};
  var content=new Panel{AutoScroll=true,BackColor=Color.White,BorderStyle=BorderStyle.None,Bounds=new Rectangle(20,52,560,439),Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom};
  f.Controls.Add(content);
  GuideLink(f,"飞书开发者后台 ↗",10,11,150,()=>BrowseGuide("https://open.feishu.cn/app"));
  GuideLink(f,"打开 Aily ↗",165,11,115,()=>BrowseGuide("https://aily.feishu.cn/"));
  GuideLink(f,"官方接入说明 ↗",295,11,145,()=>BrowseGuide(AilyDocs));
  GuideLink(f,"查表接口 ↗",447,11,115,()=>BrowseGuide("https://open.feishu.cn/document/server-docs/docs/bitable-v1/app-table-record/search"));
  using(var reader=new StreamReader(typeof(Hifumi).Assembly.GetManifestResourceStream("AilyGuide"),Encoding.UTF8))
  {
   var heading=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel);
   f.Disposed+=(s,e)=>heading.Dispose();
   string line;int y=12;
   while((line=reader.ReadLine())!=null&&line!="## 飞书官方参考"){
    if(line.Length==0){y+=7;continue;}
    bool title=line.StartsWith("#");
    var label=new Label{AutoSize=true,MaximumSize=new Size(505,0),Font=title?heading:f.Font,ForeColor=title?Color.FromArgb(139,51,88):Color.FromArgb(60,46,64),UseMnemonic=false,Text=line.TrimStart('#',' '),Location=new Point(14,y)};
    content.Controls.Add(label);y+=label.PreferredHeight+7;
   }
  }
  f.KeyPreview=true;f.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)f.Close();};return f;
 }
 void ShowGuide(){using(var f=MakeGuide())f.ShowDialog(ailyForm);}
 static string AgentFromInput(string text){
  string value=text.Trim();
  Uri u;
  if(!Uri.TryCreate(value,UriKind.Absolute,out u))return value;
  if(u.Scheme!="https"||!(u.Host.EndsWith(".feishu.cn",StringComparison.OrdinalIgnoreCase)||u.Host=="feishu.cn"))return "";
  var m=Regex.Match(u.AbsolutePath,@"/ai/custom_agent/(agent_[a-zA-Z0-9_-]+)(?:/|$)");
  return m.Success?m.Groups[1].Value:"";
 }
 static bool CanConnect(Agent a,bool sync){return a.Ready&&(!sync||Agent.Valid(a.book)&&Agent.Valid(a.table));}
 void ConfigView(){
  HeaderA("连接飞书 Aily");
  GuideLink(ailyForm,"操作手册  ›",343,14,116,ShowGuide);
  AddA(new Label{Text="只需填写以下三项即可对话。凭证在本机加密保存。"},22,55,440,26);
  var fields=new TextBox[5];var values=new[]{agent.app,agent.secret,agent.id,agent.book,agent.table};
  var titles=new[]{"自建应用 App ID","应用密钥 App Secret","智能体 Agent ID 或开发后台网址","多维表格 App Token","数据表 Table ID"};
  var inbox=new CheckBox{Name="inbox",Text="启用多维表格收件箱（可选）",Checked=agent.table!=""};
  for(int i=0;i<3;i++){
   AddA(new Label{Text=titles[i]},22,89+i*60,308,22);
   fields[i]=AddA(new TextBox{Text=values[i],UseSystemPasswordChar=i==1,AccessibleName=titles[i]},22,112+i*60,430,28);
  }
  GuideLink(ailyForm,"在哪里找？",344,203,110,delegate{
   MessageBox.Show(ailyForm,"在浏览器打开目标智能体的开发后台。\n\n地址栏示例\n…/ai/custom_agent/agent_XXXX/builder/persona\n\n复制 agent_XXXX，或直接粘贴完整开发网址。飞书聊天名片不显示该 ID。若只有应用 ID，请核对是否为团队智能体。","在哪里找到 Agent ID");
  }).BringToFront();
  fields[2].Leave+=(s,e)=>{string id=AgentFromInput(fields[2].Text);if(Agent.Valid(id))fields[2].Text=id;};
  AddA(inbox,22,272,425,28);
  AddA(new Label{Text="接收工作流写入的提醒，每 30 秒检查一次。不会读取私聊。"},22,303,440,43);
  var extra=AddA(new Panel(),21,345,434,69);
  for(int i=3;i<5;i++){
   int x=(i-3)*222;
   extra.Controls.Add(new Label{Text=titles[i],Bounds=new Rectangle(x,0,209,23)});
   fields[i]=new TextBox{Text=values[i],AccessibleName=titles[i],Bounds=new Rectangle(x,25,207,28)};
   extra.Controls.Add(fields[i]);
  }
  var hint=AddA(new Label{Text="例如，Aily 每天生成日报时，往表里新增一行，日富美就会提醒你查看。",ForeColor=Color.FromArgb(120,90,109)},22,348,420,68);
  Action toggle=delegate{extra.Visible=inbox.Checked;hint.Visible=!inbox.Checked;};
  inbox.CheckedChanged+=(s,e)=>toggle();toggle();
  AButton("连接并保存",22,427,144,delegate{
   if(ailyBusy||inboxBusy)return;
   var a=new Agent{app=fields[0].Text.Trim(),secret=fields[1].Text.Trim(),id=AgentFromInput(fields[2].Text),book=inbox.Checked?fields[3].Text.Trim():"",table=inbox.Checked?fields[4].Text.Trim():""};
   if(!Agent.Valid(a.id)||a.id.StartsWith("cli_")||a.id==a.app){ailyState.Text="请检查智能体开发后台网址，或点击「在哪里找？」。";return;}
   if(!CanConnect(a,inbox.Checked)){ailyState.Text="请填写前三项。启用收件箱时，请同时填写两个表格标识。";return;}
   if(a.app==agent.app&&a.id==agent.id&&a.table==agent.table&&a.book==agent.book)a.seen=new List<string>(agent.seen);
   RunAgent(a,null,true);
  });
  if(agent.Ready){
   AButton("返回对话",178,427,128,delegate{if(!ailyBusy)ChatView();});
   AButton("断开连接",318,427,134,delegate{
    if(ailyBusy||inboxBusy)return;
    try{if(File.Exists(ailyPath))File.Delete(ailyPath);}catch{ailyState.Text="无法清除本机凭证";return;}
    agent=new Agent();log=inboxStatus="";unread=0;ConfigView();
   });
  }
 }
 void ChatView(){
  HeaderA("飞书 Aily");GuideLink(ailyForm,"操作手册",140,15,99,ShowGuide).BringToFront();
  AButton("新会话",252,13,92,delegate{if(!ailyBusy&&!inboxBusy&&agent.pending==""){agent.session="";log="";transcript.Clear();ailyState.Text="发送后新建会话";}});
  AButton("配置",356,13,96,delegate{if(!ailyBusy)ConfigView();});
  transcript=AddA(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,Text=log.Length==0?"可以在这里提问、下达任务，或查看工作流同步的消息。":log,MaxLength=64000},22,66,430,252);
  var input=AddA(new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=5000},22,330,430,83);
  AButton("查结果",22,427,108,delegate{
   if(agent.pending==""){ailyState.Text="当前没有待查询的对话";return;}RunAgent(agent,null,false);
  });
  AButton("同步收件箱",142,427,132,delegate{if(agent.table==""){ailyState.Text="请先配置收件箱";return;}nextInbox=0;PollAily();});
  AButton("发送给智能体",286,427,166,delegate{
   if(ailyBusy||inboxBusy||agent.pending!=""){ailyState.Text="正在处理，请稍后查询结果";return;}
   string msg=input.Text.Trim();if(msg=="")return;input.Clear();Log("我",msg);RunAgent(agent,msg,false);
  });
  ailyState.Text=agent.pending!=""?"有未完成的任务，请点「查结果」":agent.table==""?"已连接 · 仅发送你在这里提交的消息":"已连接 · 每 30 秒同步收件箱";
 }
 static int AilyTest(){
  var a=new Agent{app="cli_demo",id="agent_demo",secret="test"};
  if(AgentFromInput("https://demo.feishu.cn/ai/custom_agent/agent_demo/builder/persona?test=1")!="agent_demo"||AgentFromInput("https://demo.feishu.cn/other")!=""||AgentFromInput("agent_demo")!="agent_demo")return 91;
  if(!CanConnect(a,false)||CanConnect(a,true))return 90;
  int n=0;
  a.fake=delegate(string path,object body){
   if(path.StartsWith("auth/"))return new Map{{"tenant_access_token","test"},{"expire",7200}};
   if(path.EndsWith("/sessions"))return new Map{{"session_id","s_1"}};
   if(path.EndsWith("/sessions/s_1/runs"))return new Map{{"agent_chat_id","c_1"}};
   if(path.EndsWith("/agent_chats/c_1"))return new Map{{"status",n++==0?"Queued":"Completed"},{"content",new object[]{new Map{{"text","收到"}}}}};
   if(path.StartsWith("bitable/"))return new Map{{"items",new object[]{new Map{{"record_id","rec1"},{"fields",new Map{{"消息","提醒"}}}}}}};
   throw new Exception();
  };
  a.Send("测试");if(a.Read()!=null||a.Read()!="收到"||a.pending!="")return 86;
  a.Send("下一轮");if(a.Read()!="收到"||a.Inbox().Count!=1||a.Inbox().Count!=0)return 87;
  var js=new JavaScriptSerializer();if(!js.Deserialize<Agent>(js.Serialize(a=new Agent{app="cli_demo",id="agent_demo",secret="test"})).Ready)return 88;
  using(var p=new Hifumi(true))using(var sheet=new Bitmap(760,290))using(var g=Graphics.FromImage(sheet)){
   p.simulated=Point.Empty;p.center=new Point(400,400);p.scale=2;g.Clear(Color.LavenderBlush);
   for(int i=0;i<4;i++){
    p.style=i/2;p.previous=-1;p.pose=i%2==0?0:18;Rectangle r;
    using(var frame=p.Frame(out r))g.DrawImageUnscaled(frame,i*190-16,8);
   }
   sheet.Save("work/sit29.png",System.Drawing.Imaging.ImageFormat.Png);
   p.ailyForm=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Location=new Point(-12000,-12000),ShowInTaskbar=false,ClientSize=new Size(478,530),BackColor=Color.FromArgb(255,248,250),ForeColor=Color.FromArgb(74,41,66)};p.ailyForm.Font=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel);p.ConfigView();p.ailyForm.Show();p.ailyForm.Refresh();
   using(var guide=MakeGuide()){
    guide.FormBorderStyle=FormBorderStyle.None;guide.StartPosition=FormStartPosition.Manual;guide.Location=new Point(-12000,-12000);guide.Show();guide.Refresh();
    using(var shot=new Bitmap(guide.Width,guide.Height)){guide.DrawToBitmap(shot,guide.ClientRectangle);shot.Save("work/guide.png",System.Drawing.Imaging.ImageFormat.Png);}
    var content=(Panel)guide.Controls[0];string guideText="";foreach(Control line in content.Controls)guideText+=line.Text;
    if(!guideText.Contains("创建时间")||!guideText.Contains("10007"))return 89;
   }
   var check=(CheckBox)p.ailyForm.Controls.Find("inbox",false)[0];
   using(var shot=new Bitmap(478,530)){
    p.ailyForm.DrawToBitmap(shot,p.ailyForm.ClientRectangle);shot.Save("work/connect.png",System.Drawing.Imaging.ImageFormat.Png);
    check.Checked=true;p.ailyForm.Refresh();
    p.ailyForm.DrawToBitmap(shot,p.ailyForm.ClientRectangle);shot.Save("work/inbox.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   p.ChatView();p.ailyForm.Dispose();
  }
  return 0;
 }
}
