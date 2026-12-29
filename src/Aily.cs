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
 partial class Agent {
  public string app="",secret="",id="",table="",book="",session="",pending="";
  public List<string> seen=new List<string>();
  [ScriptIgnore]public bool HasApp{get{return Valid(app)&&app.StartsWith("cli_")&&!string.IsNullOrWhiteSpace(secret);}}
  public bool Ready{get{return HasApp&&Valid(id)&&!id.StartsWith("cli_");}}
  public static bool Valid(string s){return s!=null&&Regex.IsMatch(s,@"\A[A-Za-z0-9_-]{1,180}\z");}
  public static Agent Load(){
   var data=ProtectedData.Unprotect(File.ReadAllBytes(ailyPath),null,DataProtectionScope.CurrentUser);
   return new JavaScriptSerializer().Deserialize<Agent>(Encoding.UTF8.GetString(data));
  }
  public static object Get(Map m,string k){object v;return m!=null&&m.TryGetValue(k,out v)?v:null;}
  public static string S(Map m,string k){return Convert.ToString(Get(m,k));}
  public static string Text(object v){
   if(v is string)return (string)v;
   if(v is System.Collections.IList){var parts=new List<string>();foreach(var x in (System.Collections.IList)v){string t=Text(x);if(t!="")parts.Add(t);}return string.Join("\n",parts);}
   var m=v as Map;if(m!=null)foreach(var k in new[]{"text","content","answer","message","assistant_message","output","value","body","elements","columns","fields","div","title"}){var t=Text(Get(m,k));if(t!="")return t;}
   return "";
  }
  [ScriptIgnore]public Func<string,object,Map> fake;
  string token="";DateTime expires;
  Map Request(string path,object body,bool user=false,bool retried=false){
   string credential=user?Access():token;
   if(fake!=null)return fake(path,body);
   var js=new JavaScriptSerializer();
   var req=(HttpWebRequest)WebRequest.Create("https://open.feishu.cn/open-apis/"+path);
   req.Method=body==null?"GET":"POST";req.AllowAutoRedirect=false;req.KeepAlive=false;req.ServicePoint.Expect100Continue=false;req.Timeout=req.ReadWriteTimeout=30000;
   if(!path.StartsWith("auth/"))req.Headers["Authorization"]="Bearer "+credential;
   if(body!=null){
    req.ContentType="application/json; charset=utf-8";var bytes=Encoding.UTF8.GetBytes(js.Serialize(body));
    using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
   }
   WebResponse resp;
   try{resp=req.GetResponse();}catch(WebException ex){if(ex.Response==null)throw;resp=ex.Response;}
   using(resp)using(var rd=new StreamReader(resp.GetResponseStream(),Encoding.UTF8)){
    var m=js.Deserialize<Map>(rd.ReadToEnd());string code=S(m,"code");
    if(user&&(code=="99991677"||code=="99991668"||code=="99991663")){if(!retried){Access(credential);return Request(path,body,true,true);}throw new ApplicationException("飞书登录失效，请在设置中重新授权。");}
    if(user&&code=="2200"&&body==null)throw new ApplicationException("2200 · 飞书暂未返回会话数据。");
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
   if(!HasApp||(!Ready&&!string.IsNullOrEmpty(id)))throw new ApplicationException("请检查应用凭证或智能体 ID");
   Auth();if(!Ready||Valid(session))return;
   var m=Request(Root+"sessions",new{name="日富美 · 桌面会话"});
   session=S(m,"session_id");if(session=="")session=S(Get(m,"session") as Map,"session_id");
   if(!Valid(session))throw new ApplicationException("未获得会话 ID，请检查智能体类型");
  }
  public void Send(string input){
   if(!Ready)throw new ApplicationException("未配置 Aily 智能体，消息未发送。");
   Connect();
   if(Valid(pending))throw new ApplicationException("请先查询上一轮结果");
   var m=Request(Root+"sessions/"+session+"/runs",new{stream=false,user_message=new{content=new[]{new{type="text",text=input}}}});
   pending=S(m,"agent_chat_id");if(pending=="")pending=S(Get(m,"agent_chat") as Map,"agent_chat_id");
   if(!Valid(pending))throw new ApplicationException("未返回对话 ID，请在飞书核对执行情况，避免重复提交");
  }
  public string Read(){
   if(!Ready)throw new ApplicationException("未配置 Aily 智能体");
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
   var results=new List<string>();var items=Get(m,"items") as System.Collections.IList??new object[0];
   for(int i=items.Count-1;i>=0;i--){
    var row=items[i] as Map;string key=S(row,"record_id");var msg=Text(Get(Get(row,"fields") as Map,"消息"));
    if(key==""||seen.Contains(key)||string.IsNullOrWhiteSpace(msg))continue;
    seen.Add(key);results.Add(msg);
   }
   if(seen.Count>200)seen.RemoveRange(0,seen.Count-200);
   return results;
  }
 }
 Agent agent=new Agent();
 Form ailyForm;Label ailyState;
 bool ailyBusy,inboxBusy;long ailyNotice,nextInbox;
 int unread;string inboxStatus="";
 string AilyHint{get{return unread>0?unread+" 条新消息":ailyBusy?"正在处理":agent.Ready||agent.SignedIn?"打开对话":"本机对话";}}
 void LoadAily(){try{if(File.Exists(ailyPath))agent=Agent.Load();}catch{inboxStatus="本机配置无法解密，请重新连接";}}
 void Receive(string text){
  AddMessage(false,text);
  if(ChatOpen&&ailyForm.Visible&&ailyForm.ContainsFocus)return;
  unread++;chatFirst=true;ailyNotice=long.MaxValue;RefreshResult();
 }
 void OnUI(Action fn){try{BeginInvoke(fn);}catch(InvalidOperationException){}}
 static string Failure(Exception e){return e is ApplicationException?e.Message:e is WebException?"连接飞书超时或网络不可用，请检查网络。":"请检查飞书接口配置或本机凭证存储。";}
 void PollAily(){
  if(!agent.HasApp||!Agent.Valid(agent.book)||!Agent.Valid(agent.table)||inboxBusy||ailyBusy||tNow<nextInbox)return;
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
     a.Save();OnUI(delegate{ailyBusy=false;if(agent.app!=a.app||agent.id!=a.id){messages.Clear();draft="";}agent=a;MarkChatRead();nextInbox=0;ChatView();if(!a.Ready)ailyState.Text=a.SignedIn?a.LoginStatus:"应用已验证，请在飞书设置中登录。";});return;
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
    OnUI(delegate{ailyBusy=false;ailyState.Text=Failure(ex);if(!connect)Receive(Failure(ex));});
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
 void OpenAily(bool sync=true){
  HideSpeech();
  if(ailyForm==null||ailyForm.IsDisposed){
   ailyForm=new PhoneForm{Text="日富美   /   对话",Font=new Font("Microsoft YaHei UI",10,FontStyle.Regular,GraphicsUnit.Pixel),StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(478,530),BackColor=Color.FromArgb(255,248,250),ForeColor=Color.FromArgb(74,41,66),FormBorderStyle=FormBorderStyle.FixedSingle,MaximizeBox=false,TopMost=life.Pin,AutoScaleMode=AutoScaleMode.None};
   ailyForm.Font=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel);
   DragHeader(ailyForm);EnablePhoneResize((PhoneForm)ailyForm);ailyForm.KeyPreview=true;ailyForm.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;if(ChatOpen)PocketPhone();else BackToChat();}};
   ailyForm.FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;if(PhoneActive)PocketPhone();else ailyForm.Hide();}};
   ailyForm.Activated+=(s,e)=>{if(ChatOpen&&unread>0){ScrollChat();MarkChatRead();}};
   ChatView();
  }
  ((PhoneForm)ailyForm).CancelTuck();if(!ChatOpen&&(!ailyBusy||waitingBot))ChatView();
  if(!ailyForm.Visible&&!simulated.HasValue&&ChatOpen){var anchor=Actual();var bounds=Screen.FromRectangle(anchor).WorkingArea;int w=ailyForm.Width,h=ailyForm.Height;int x=anchor.Left-w-14;if(x<bounds.Left)x=anchor.Right+14;ailyForm.StartPosition=FormStartPosition.Manual;ailyForm.Location=new Point(Clip(x,bounds.Left,bounds.Right-w),Clip(anchor.Bottom-h,bounds.Top,bounds.Bottom-h));}
  ailyForm.WindowState=FormWindowState.Normal;ailyForm.Show();ailyForm.Activate();if(ChatOpen){ScrollChat();compose.Focus();MarkChatRead();if(sync)RecentChat();}
 }
 void HeaderA(string title){
  SetPhone(false);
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
 static bool CanConnect(Agent a,bool sync){return a.HasApp&&(a.id==""||a.Ready)&&(!sync||Agent.Valid(a.book)&&Agent.Valid(a.table));}
 static string BotUrl(string id){
  return Regex.IsMatch(id,@"\Acli_[a-zA-Z0-9]+\z")?"https://applink.feishu.cn/client/bot/open?appId="+id:"";
 }
 string DefaultApp(){if(agent.HasApp)return agent.app;try{string v=File.ReadAllText(Path.Combine(Application.StartupPath,"feishu-bot.txt")).Trim();if(BotUrl(v)!="")return v;}catch{}return "";}
 void SettingsRow(int y,string title,string detail,string action,Action click,bool enabled=true){
  var row=AddA(new Panel{BackColor=Color.White},21,y,436,67);
  row.Region=Home.Rounded(436,67,14);
  row.Controls.Add(new Label{Text=title,AutoSize=false,Bounds=new Rectangle(15,8,282,25),Font=new Font(ailyForm.Font,FontStyle.Bold)});
  row.Controls.Add(new Label{Text=detail,AutoEllipsis=true,Bounds=new Rectangle(15,35,292,24),ForeColor=Color.FromArgb(119,99,119),Font=new Font("Microsoft YaHei UI",13,GraphicsUnit.Pixel)});
  var act=GuideLink(row,action,303,18,121,click);act.Enabled=enabled;act.BackColor=Color.FromArgb(251,237,244);act.Region=Home.Rounded(121,29,10);
 }
 void BackToChat(){ChatView();MarkChatRead();compose.Focus();}
 void StopReply(){
  if(waitingBot){stopBot=true;ailyState.Text="正在停止查询…";return;}
  if(ailyBusy||agent.questionId=="")return;
  string old=agent.questionId;agent.questionId="";
  try{agent.Save();}catch{agent.questionId=old;ailyState.Text="无法保存";return;}
  BotView();ailyState.Text="已停止查询，飞书中的任务不受影响。";
 }
 void BotView(){
  HeaderA("飞书设置");
  ailyForm.Controls[0].Bounds=new Rectangle(180,13,150,35);
  GuideLink(ailyForm,"‹  返回对话",11,15,116,BackToChat);
  GuideLink(ailyForm,"操作手册",350,15,107,ShowGuide);
  bool live=agent.SignedIn;bool pending=agent.questionId!=""||waitingBot;
  AddA(new Label{Text="账号与连接",ForeColor=Color.FromArgb(137,76,105)},26,60,260,24);
  SettingsRow(86,live?agent.botName:agent.Ready?"飞书 Aily":"飞书账号",live?agent.LoginStatus:agent.Ready?"已配置 Aily 智能体":agent.HasApp?"请登录后使用机器人单聊":"先填写应用凭证",live?"重新授权":"登录飞书",()=>StartBot(true,null),agent.HasApp&&!agent.Ready&&!ailyBusy);
  SettingsRow(161,"应用配置",agent.HasApp?"应用凭证已保存 · 修改或断开连接":"填写 App ID 和 App Secret","配置  ›",ConfigView,!ailyBusy&&!inboxBusy);
  AddA(new Label{Text="消息与回复",ForeColor=Color.FromArgb(137,76,105)},26,247,260,24);
  if(agent.Ready){
   SettingsRow(273,"查询任务",agent.pending!=""?"有待查任务":"暂无待查任务","查结果",()=>RunAgent(agent,null,false),!ailyBusy&&agent.pending!="");
   SettingsRow(348,"多维表格",agent.table==""?"未配置收件箱":"同步工作流消息","同步收件箱",()=>{nextInbox=0;PollAily();},agent.table!=""&&!inboxBusy);
   GuideLink(ailyForm,"新会话",160,429,158,delegate{if(!ailyBusy&&!inboxBusy&&agent.pending==""){string prev=agent.session;agent.session="";try{agent.Save();}catch{agent.session=prev;ailyState.Text="无法保存会话";return;}messages.Clear();BackToChat();}});
  }else{
   SettingsRow(273,"查询回复",waitingBot?"正在自动查询，无需重发":pending?"上一条消息还在等待回复":"发送后自动查询，当前没有待查消息","查回复",delegate{BackToChat();StartBot(false,null);},pending&&live&&!ailyBusy);
   SettingsRow(348,"结束等待","只停止本机查询，不会取消飞书任务","结束等待",StopReply,pending);
   GuideLink(ailyForm,"在飞书中打开单聊  ↗",116,429,245,()=>BrowseGuide(BotUrl(agent.app))).Enabled=agent.HasApp;
  }
  ailyState.Text=unread>0?"收到新回复，返回对话查看。":"";
 }

 void ConfigView(){
  HeaderA("应用配置");ailyForm.Controls[0].Bounds=new Rectangle(180,13,149,35);GuideLink(ailyForm,"‹  返回设置",11,15,116,delegate{if(!ailyBusy)BotView();});
  GuideLink(ailyForm,"操作手册  ›",343,14,116,ShowGuide);
  AddA(new Label{Text="只填前两项可验证应用。凭证在本机加密保存。"},22,55,440,26);
  var fields=new TextBox[5];var values=new[]{DefaultApp(),agent.secret,agent.id,agent.book,agent.table};
  var titles=new[]{"自建应用 App ID","应用密钥 App Secret","Aily 智能体 ID 或网址（选填）","多维表格 App Token","数据表 Table ID"};
  var inbox=new CheckBox{Name="inbox",Text="启用多维表格收件箱（可选）",Checked=agent.table!=""};
  for(int i=0;i<3;i++){
   AddA(new Label{Text=titles[i]},22,89+i*60,308,22);
   fields[i]=AddA(new TextBox{Text=values[i],UseSystemPasswordChar=i==1,AccessibleName=titles[i]},22,112+i*60,430,28);
  }
  GuideLink(ailyForm,"在哪里找？",344,203,110,delegate{
   MessageBox.Show(ailyForm,"只验证应用时请留空。使用 Aily 对话才需要此项。\n\n地址栏示例\n…/ai/custom_agent/agent_XXXX/builder/persona\n\n复制 agent_XXXX，或直接粘贴完整开发网址。飞书聊天名片不显示该 ID。若只有应用 ID，请核对是否为团队智能体。","在哪里找到 Agent ID");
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
  var hint=AddA(new Label{Text="留空智能体 ID 时，验证后请在飞书设置点击「登录飞书」授权机器人单聊。",ForeColor=Color.FromArgb(120,90,109)},22,348,420,68);
  Action toggle=delegate{extra.Visible=inbox.Checked;hint.Visible=!inbox.Checked;};
  inbox.CheckedChanged+=(s,e)=>toggle();toggle();
  AButton("验证并保存",22,427,144,delegate{
   if(ailyBusy||inboxBusy||renewing||fetching){ailyState.Text="正在同步，请稍后再试。";return;}
   var a=new Agent{app=fields[0].Text.Trim(),secret=fields[1].Text.Trim(),id=AgentFromInput(fields[2].Text),book=inbox.Checked?fields[3].Text.Trim():"",table=inbox.Checked?fields[4].Text.Trim():""};
   if(fields[2].Text.Trim()!=""&&(!Agent.Valid(a.id)||a.id.StartsWith("cli_")||a.id==a.app)){ailyState.Text="请检查智能体开发后台网址，或点击「在哪里找？」。";return;}
   if(!CanConnect(a,inbox.Checked)){ailyState.Text="请填写 cli_ 开头的 App ID 和密钥。启用收件箱须填表格标识。";return;}
   if(a.app==agent.app&&a.id==agent.id&&a.table==agent.table&&a.book==agent.book)a.seen=new List<string>(agent.seen);
   a.KeepSession(agent);RunAgent(a,null,true);
  });

  if(agent.HasApp){
   AButton("断开连接",318,427,134,delegate{
    if(ailyBusy||inboxBusy||renewing||fetching){ailyState.Text="正在同步，请稍后再试。";return;}
    try{if(File.Exists(ailyPath))File.Delete(ailyPath);}catch{ailyState.Text="无法清除本机凭证";return;}
    agent=new Agent();messages.Clear();inboxStatus="";MarkChatRead();ConfigView();
   });
  }
 }
 static int AilyTest(){if(BotUrl("cli_test")!="https://applink.feishu.cn/client/bot/open?appId=cli_test"||BotUrl("cli_x&y")!=""||BotUrl("")!="")return 95;
  var appOnly=new Agent{app="cli_demo",secret="test"};int authCalls=0;
  appOnly.fake=delegate(string path,object body){if(path!="auth/v3/tenant_access_token/internal")throw new Exception();authCalls++;return new Map{{"tenant_access_token","mock"},{"expire",7200}};};
  if(!CanConnect(appOnly,false)||appOnly.Ready||CanConnect(appOnly,true))return 98;
  appOnly.Connect();if(authCalls!=1||appOnly.session!="")return 99;
  try{appOnly.Send("test");return 100;}catch(ApplicationException){}
  appOnly.secret="";if(CanConnect(appOnly,false))return 101;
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
   p.ailyForm=new PhoneForm{AutoScaleMode=AutoScaleMode.None,FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Location=new Point(-12000,-12000),ShowInTaskbar=false,ClientSize=new Size(478,530),BackColor=Color.FromArgb(255,248,250),ForeColor=Color.FromArgb(74,41,66)};p.ailyForm.Font=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel);p.BotView();p.ConfigView();p.ailyForm.Show();p.ailyForm.Refresh();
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
   p.ChatView();p.ailyForm.Hide();p.life.Tasks.Add(new Todo{Title="测试待办"});p.Receive(p.LocalReply("待办"));if(!p.ShowChatResult||!p.messages[0].text.Contains("测试待办"))return 96;p.BotView();p.OpenAily();if(!p.ChatOpen||p.unread!=0)return 97;p.ailyForm.Refresh();using(var shot=new Bitmap(478,530)){p.ailyForm.DrawToBitmap(shot,p.ailyForm.ClientRectangle);shot.Save("work/chat.png",System.Drawing.Imaging.ImageFormat.Png);}p.agent=new Agent{app="cli_mock",secret="mock",botName="测试助手",botId="ou_test",userToken="test",validUntil=DateTime.UtcNow.AddMinutes(5)};p.BotView();p.ailyForm.Refresh();using(var view=new Bitmap(478,530)){p.ailyForm.DrawToBitmap(view,p.ailyForm.ClientRectangle);view.Save("work/settings.png",System.Drawing.Imaging.ImageFormat.Png);}p.BackToChat();p.messages.Clear();p.AddMessage(true,"云堇，今天的工作还顺利吗？");p.AddMessage(false,"嗯，刚刚把今天的安排整理好了。\n你呢，画稿完成了吗？");p.AddMessage(true,"……还差一点点。宗次郎在旁边陪着我。");
p.ailyForm.Refresh();p.jobs=1;p.ailyBusy=true;for(int skin=0;skin<2;skin++){p.style=skin;if(p.DisplayPose!=3)return 119;Rectangle pr;p.previewTime=skin*1000;using(var initial=p.Frame(out pr)){}p.previewTime+=510;using(var frame=p.Frame(out pr))frame.Save("work/phone-pet"+skin+".png",System.Drawing.Imaging.ImageFormat.Png);}p.jobs=0;p.ailyBusy=false;if(!p.PhoneActive||p.DisplayPose!=3)return 115;using(var view=new Bitmap(p.ailyForm.Width,p.ailyForm.Height)){p.ailyForm.DrawToBitmap(view,p.ailyForm.ClientRectangle);view.Save("work/phone.png",System.Drawing.Imaging.ImageFormat.Png);}
for(int i=0;i<6;i++)p.AddMessage(i%2==0,"消息 "+i+"\n第一行\n第二行\n第三行");
if(p.messages.Count!=5||p.messages[0].text.IndexOf("消息 1")!=0)return 120;
float small=0;foreach(int wide in new[]{330,540}){
 p.ailyForm.ClientSize=new Size(wide,wide+155);p.ailyForm.Region=Home.Rounded(wide,wide+155,41);p.LayoutPhone();p.ailyForm.Refresh();
 if(p.stream.Font.Size<=small||p.compose.Font.Size!=p.stream.Font.Size)return 121;small=p.stream.Font.Size;
 if(p.ResizeSide(new Point(wide-21,wide+134))!=10)return 122;
 if(p.stream.Controls[p.stream.Controls.Count-1].Bottom>p.stream.ClientSize.Height+2)return 123;
 using(var v=new Bitmap(wide,wide+155)){p.ailyForm.DrawToBitmap(v,p.ailyForm.ClientRectangle);v.Save("work/scale"+wide+".png",System.Drawing.Imaging.ImageFormat.Png);}
}
for(int skin=0;skin<2;skin++){p.style=skin;p.previous=-1;p.previewTime=108;p.phoneTap=0;Rectangle r2;
 using(var first=p.Frame(out r2)){}p.previewTime=543;
 using(var still=p.Frame(out r2)){p.phoneTap=950;using(var tap=p.Frame(out r2)){int dif=0;for(int y=0;y<tap.Height;y++)for(int x=0;x<tap.Width;x++)if(still.GetPixel(x,y)!=tap.GetPixel(x,y)){if(y<tap.Height*.27||y>tap.Height*.61)return 124;dif++;}if(dif<10)return 125;}}}
for(int skin=0;skin<2;skin++){
 p.style=skin;p.life.End=DateTime.Now.AddMinutes(20);p.life.Rest=p.life.Paused=false;p.previous=-1;p.phoneTap=0;p.jobs=1;p.ailyBusy=true;p.typingUntil=9000;
 if(p.DisplayPose!=SeatedPhone)return 145;Rectangle r3;
 using(var first=p.Frame(out r3)){}p.previewTime=978;
 using(var still=p.Frame(out r3)){p.phoneTap=1500;using(var tap=p.Frame(out r3)){int dif=0;for(int y=0;y<tap.Height;y++)for(int x=0;x<tap.Width;x++)if(still.GetPixel(x,y)!=tap.GetPixel(x,y)){if(y<tap.Height*.55||y>tap.Height*.84)return 146;dif++;}if(dif<10)return 147;}}
 p.Sprite(SeatedPhone).Save("work/seated-phone-"+skin+".png",System.Drawing.Imaging.ImageFormat.Png);
 p.ailyForm.Hide();if(p.DisplayPose!=25)return 148;p.typingUntil=0;if(p.DisplayPose!=26)return 149;p.jobs=0;p.ailyBusy=false;if(p.DisplayPose!=18)return 150;
 p.ailyForm.Show();p.life.End=DateTime.MinValue;p.fixedPose=18;if(p.DisplayPose!=SeatedPhone)return 151;p.fixedPose=-1;p.sitUntil=p.tNow+1500;if(p.DisplayPose!=SeatedPhone)return 152;p.sitUntil=0;if(p.DisplayPose!=3)return 153;
}
p.compose.Text="草稿";p.BotView();if(p.PhoneActive)return 116;p.BackToChat();if(p.compose.Text!="草稿")return 117;var close=(PocketButton)p.ailyForm.Controls["PocketButton"];
var before=p.ailyForm.Bounds;
close.PerformClick();if(!close.smiling)return 181;
var timeout=System.Diagnostics.Stopwatch.StartNew();
while(p.PhoneActive&&timeout.ElapsedMilliseconds<2000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
if(p.PhoneActive||p.ailyForm.Opacity!=1||p.ailyForm.Bounds!=before||!p.ailyForm.Enabled||close.smiling)return 118;
p.OpenAily(false);if(!p.PhoneActive||p.compose.Text!="草稿")return 182;
close.PerformClick();p.OpenAily(false);if(close.smiling||!p.ailyForm.Enabled)return 183;
p.ailyForm.Dispose();
  }
  return 0;
 }
}
