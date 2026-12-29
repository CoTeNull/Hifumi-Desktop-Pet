using System;
using System.Text;
using System.IO;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;
partial class Hifumi {
 partial class Agent {
  public string userToken="",botId="",botName="",questionId="",conversation="",since="";
  public DateTime validUntil;

  const string needed="im:message im:message.send_as_user im:message.p2p_msg:get_as_user";
  Map OAuth(bool first,string code,bool renew=false){
   if(fake!=null)return fake(renew?"refresh":first?"device":"token",renew?code:null);
   var req=(HttpWebRequest)WebRequest.Create("https://accounts.feishu.cn/"+(first?"oauth/v1/device_authorization":"oauth/v3/token"));
   req.Method="POST";req.ContentType="application/x-www-form-urlencoded";req.AllowAutoRedirect=false;req.KeepAlive=false;req.ServicePoint.Expect100Continue=false;req.Timeout=req.ReadWriteTimeout=30000;
   if(first)req.Headers["Authorization"]="Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes(app+":"+secret));
   var form="client_id="+Uri.EscapeDataString(app)+(first?"&scope="+Uri.EscapeDataString(needed+" offline_access"):"&grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Adevice_code&client_secret="+Uri.EscapeDataString(secret)+"&device_code="+Uri.EscapeDataString(code));
   if(renew)form="client_id="+Uri.EscapeDataString(app)+"&client_secret="+Uri.EscapeDataString(secret)+"&grant_type=refresh_token&refresh_token="+Uri.EscapeDataString(code);
   var bytes=Encoding.UTF8.GetBytes(form);using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
   WebResponse res;try{res=req.GetResponse();}catch(WebException e){if(e.Response==null)throw;res=e.Response;}
   using(res)using(var rd=new StreamReader(res.GetResponseStream()))return new JavaScriptSerializer().Deserialize<Map>(rd.ReadToEnd());
  }
  static int Number(Map m,string key,int fallback){int n;return int.TryParse(S(m,key),out n)&&n>0?n:fallback;}
  [ScriptIgnore] public Action<string> progress;
  T Retry<T>(string stage,Func<T> run){
   for(int i=0;;i++){
    try{return run();}catch(WebException e){
     string problem=stage+" · "+e.Status;
     if(i>=3||e.Status==WebExceptionStatus.TrustFailure||e.Status==WebExceptionStatus.SecureChannelFailure)throw new ApplicationException(problem+"，请重试。");
     if(progress!=null)progress(problem+"，正在重试 "+(i+1)+"/3");Thread.Sleep(1200*(i+1));
    }
   }
  }
  public void Login(Action<string,string> open){
   Retry("应用认证",()=>{Auth();return true;});var info=Get(Retry("查询机器人",()=>Request("bot/v3/info",null)),"bot") as Map;
   string target=S(info,"open_id"),name=S(info,"app_name");
   if(!Valid(target)||!target.StartsWith("ou_"))throw new ApplicationException("未找到应用机器人，请检查飞书机器人配置。");
   var grant=Retry("申请登录",()=>OAuth(true,""));string device=S(grant,"device_code"),link=S(grant,"verification_uri_complete");
   if(link=="")link=S(grant,"verification_uri");
   Uri u;if(device==""||!Uri.TryCreate(link,UriKind.Absolute,out u)||u.Scheme!="https"||!(u.Host=="feishu.cn"||u.Host.EndsWith(".feishu.cn",StringComparison.OrdinalIgnoreCase)))throw new ApplicationException("无法启动飞书设备授权，请检查应用的 OAuth 设备授权设置。");
   open(link,S(grant,"user_code"));
   var until=DateTime.UtcNow.AddSeconds(Math.Min(900,Number(grant,"expires_in",300)));
   int interval=Math.Min(30,Number(grant,"interval",5));
   while(DateTime.UtcNow<until){
    if(fake==null)Thread.Sleep(interval*1000);
    var r=Retry("查询授权",()=>OAuth(false,device));string err=S(r,"error");
    if(err=="authorization_pending"){if(progress!=null)progress("等待飞书确认 · 核对授权码 "+S(grant,"user_code"));continue;}
    if(err=="slow_down"){interval=Math.Min(60,interval+5);continue;}
    if(S(r,"access_token")=="")throw new ApplicationException("飞书未批准授权或授权已过期，请重新登录。");
    var scopes=new List<string>(S(r,"scope").Split(' '));
    if(S(r,"scope")!="")foreach(string scope in needed.Split(' '))if(!scopes.Contains(scope))throw new ApplicationException("缺少飞书权限 "+scope+"，请重新授权。");
    if(botId!=target){conversation=questionId=since="";}
    botId=target;botName=name;lock(tokenLock){AcceptGrant(r);}return;
   }
   throw new ApplicationException("飞书授权已过期，请重试。");
  }
  public void SendBot(string text){
   if(!SignedIn||questionId!=""||string.IsNullOrWhiteSpace(text))throw new ApplicationException("请先授权并确认没有待查的回复。");
   var body=new{receive_id=botId,msg_type="text",content=new JavaScriptSerializer().Serialize(new{text=text}),uuid=Guid.NewGuid().ToString("D")};
   var r=Request("im/v1/messages?receive_id_type=open_id",body,true);
   string chat=S(r,"chat_id"),mid=S(r,"message_id");long time;
   if(!Valid(chat)||!chat.StartsWith("oc_")||!Valid(mid)||!long.TryParse(S(r,"create_time"),out time))throw new ApplicationException("发送状态不确定，请先在飞书核对，避免重复发送。");
   conversation=chat;questionId=mid;since=(time/1000).ToString();
  }
  [ScriptIgnore]public string originalQuestion="";
  public string CheckReply(){return Retry("查询单聊",()=>BotReply());}
  public string BotReply(){
   long t;if(!SignedIn||!Valid(conversation)||!Valid(questionId)||!long.TryParse(since,out t))throw new ApplicationException("请重新授权后查询。");
      var url="im/v1/messages?container_id_type=chat&container_id="+conversation+"&start_time="+Math.Max(0L,t-1)+"&sort_type=ByCreateTimeAsc&page_size=50&card_msg_content_type=user_card_content";
   Map r;try{r=Request(url,null,true);}catch(ApplicationException e){if(!e.Message.StartsWith("2200"))throw;return null;}
   bool found=false;var parts=new List<string>();var direct=new List<string>();
   foreach(object obj in Get(r,"items") as System.Collections.IList??new object[0]){
    var m=obj as Map;if(S(m,"chat_id")!=conversation)continue;
    if(S(m,"message_id")==questionId){found=true;try{originalQuestion=Text(new JavaScriptSerializer().Deserialize<Map>(S(Get(m,"body") as Map,"content")));}catch(ArgumentException){}continue;}
    var from=Get(m,"sender") as Map;
    if(S(from,"sender_type")!="app"||(S(from,"id")!=app&&S(from,"id")!=botId)||S(m,"deleted")=="True")continue;
    bool exact=S(m,"parent_id")==questionId||S(m,"root_id")==questionId;
    if(!exact&&(!found||S(m,"parent_id")!=""||S(m,"root_id")!=""))continue;
    var raw=S(Get(m,"body") as Map,"content");string txt="";
    try{var parsed=new JavaScriptSerializer().Deserialize<Map>(raw);txt=Text(parsed);if(txt==""&&parsed!=null)txt=Text(Get(parsed,"elements"));}catch(ArgumentException){}
    if(string.IsNullOrWhiteSpace(txt))txt="收到一条飞书卡片或附件，请在飞书查看原文。";
    if(exact)direct.Add(txt);else parts.Add(txt);
   }
   if(direct.Count>0)parts=direct;
   return parts.Count==0?null:string.Join("\r\n",parts);
  }
 }
 volatile bool stopBot; bool waitingBot;
 void StartBot(bool login,string text){
  if(ailyBusy||inboxBusy||login&&(renewing||fetching)){ailyState.Text="正在同步，请稍后再试。";return;}
  stopBot=false;waitingBot=!login;var a=agent;ailyBusy=true;ailyState.Text=login?"正在打开飞书授权…":"正在等待云堇回复…";
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    if(login){
     a.progress=status=>OnUI(delegate{ailyState.Text=status;});a.Login((url,code)=>OnUI(delegate{ailyState.Text="请在飞书确认登录，核对授权码 "+code;BrowseGuide(url);}));
     a.Save();OnUI(delegate{ailyBusy=false;ChatView();ailyState.Text=a.LoginStatus;compose.Focus();if(a.questionId!="")StartBot(false,null);else RecentChat();});return;
    }
    if(text!=null){a.SendBot(text);a.Save();}
    string last=null;a.originalQuestion="";
    for(int i=0;i<50;i++){
     Thread.Sleep(i<6?2000:5000);
     if(stopBot){a.questionId="";a.Save();OnUI(delegate{waitingBot=false;ailyBusy=false;if(!ChatOpen)BotView();ailyState.Text="已停止查询。飞书中的任务不受影响。";});return;}
     string reply=a.CheckReply();if(stopBot||reply==null)continue;
     if(reply!=last){last=reply;continue;}
     a.questionId="";a.Save();OnUI(delegate{waitingBot=false;ailyBusy=false;ailyState.Text="已收到云堇的回复";if(text==null&&messages.Count==0&&a.originalQuestion!="")AddMessage(true,a.originalQuestion);Receive(reply);a.originalQuestion="";if(!ChatOpen)BotView();});return;
    }
    throw new ApplicationException("已发到飞书，暂未检测到回复。可在设置里点「查回复」，无需重发。");
   }catch(Exception ex){OnUI(delegate{waitingBot=false;ailyBusy=false;string msg=ex is WebException?(a.questionId!=""?"查询超时，请在设置里查回复，无需重发。":"发送状态不确定，请在飞书核对后再试。"):Failure(ex);if(!ChatOpen&&!login)BotView();ailyState.Text=msg;});}
  });
 }
 static int BotTest(){
  var a=new Agent{app="cli_demo",secret="example"};int sent=0;
  a.fake=delegate(string path,object body){
   if(path.StartsWith("auth/"))return new Map{{"tenant_access_token","mock"},{"expire",7200}};
   if(path=="bot/v3/info")return new Map{{"bot",new Map{{"open_id","ou_bot"},{"app_name","Demo"}}}};
   if(path=="device")return new Map{{"device_code","demo"},{"verification_uri","https://accounts.feishu.cn/"}};
   if(path=="token")return new Map{{"access_token","mock"}};
   if(body!=null){sent++;return new Map{{"message_id","om_me"},{"chat_id","oc_test"},{"create_time","100000"}};}
   Func<string,string,Map> item=(id,from)=>new Map{{"message_id",id},{"chat_id","oc_test"},{"sender",new Map{{"sender_type","app"},{"id",from}}},{"body",new Map{{"content","{\"text\":\""+id+"\"}"}}}};
   if(!path.Contains("card_msg_content_type=user_card_content"))throw new Exception();
   var answer=item("answer","cli_demo");answer["parent_id"]="om_me";answer["body"]=new Map{{"content","{\"body\":{\"elements\":[{\"tag\":\"markdown\",\"content\":\"answer\"}]}}"} };
   return new Map{{"items",new System.Collections.ArrayList{item("old","cli_demo"),item("om_me","user"),item("wrong","cli_else"),item("other","cli_demo"),answer}}};
  };
  a.Login((url,code)=>{});if(!a.SignedIn||sent!=0)return 110;
  a.SendBot("test");if(sent!=1||a.BotReply()!="answer")return 111;
  try{a.SendBot("duplicate");return 112;}catch(ApplicationException){}
  return 0;
 }
}
