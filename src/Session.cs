using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
partial class Hifumi {
 partial class Agent {
  public string refreshToken="";
  public DateTime refreshUntil;
  readonly object tokenLock=new object();
  [ScriptIgnore]public bool Renewable{get{return !string.IsNullOrEmpty(refreshToken)&&(refreshUntil==DateTime.MinValue||refreshUntil>DateTime.UtcNow);}}
  [ScriptIgnore]public bool SignedIn{get{return HasApp&&!Ready&&Valid(botId)&&((!string.IsNullOrEmpty(userToken)&&validUntil>DateTime.UtcNow)||Renewable);}}
  [ScriptIgnore]public string LoginStatus{get{return Renewable?"已授权 · 自动续期已开启":SignedIn?"临时登录 · 重新授权以开启自动续期":"请登录后使用机器人单聊";}}
  [ScriptIgnore]public string testPath;
  void AcceptGrant(Map r){
   var now=DateTime.UtcNow;
   userToken=S(r,"access_token");
   int seconds=Number(r,"expires_in",7200);
   validUntil=now.AddSeconds(seconds-Math.Min(90,seconds/10));
   refreshToken=S(r,"refresh_token");
   int life=Number(r,"refresh_token_expires_in",0);
   refreshUntil=life>0?now.AddSeconds(life):DateTime.MinValue;
  }
  public void KeepSession(Agent old){
   if(app!=old.app||id!=""||old.id!="")return;
   lock(old.tokenLock){
    userToken=old.userToken;validUntil=old.validUntil;refreshToken=old.refreshToken;refreshUntil=old.refreshUntil;
    botId=old.botId;botName=old.botName;conversation=old.conversation;questionId=old.questionId;since=old.since;
   }
  }
  public string Access(string rejected=null,bool maintain=false){
   lock(tokenLock){
    var now=DateTime.UtcNow;
    if(rejected!=null&&rejected==userToken)validUntil=DateTime.MinValue;
    bool usable=!string.IsNullOrEmpty(userToken)&&validUntil>now;
    if(usable&&(!maintain||!Renewable||validUntil>now.AddMinutes(2)))return userToken;
    if(!Renewable)throw new ApplicationException("飞书登录已过期，请在设置中重新授权。");
    Map r;
    try{r=OAuth(false,refreshToken,true);}
    catch(System.Net.WebException){throw new ApplicationException("飞书续期暂时无法联网，已保留授权，请稍后重试。");}
    if(string.IsNullOrEmpty(S(r,"access_token"))){
     string code=S(r,"code");
     if(S(r,"error")=="invalid_grant"||code=="20026"||code=="20037"){
      refreshToken="";refreshUntil=DateTime.MinValue;Save();
      if(usable)return userToken;
      throw new ApplicationException("飞书续期凭证已过期或被撤销，请在设置中重新授权。");
     }
     throw new ApplicationException("飞书暂时无法续期，请稍后重试。");
    }
    AcceptGrant(r);Save();return userToken;
   }
  }
  public void Save(){
   lock(tokenLock){
    if(fake!=null&&testPath==null)return;
    string path=testPath??ailyPath;
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    var data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
    string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
     File.WriteAllBytes(temp,ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser));
     if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }finally{if(File.Exists(temp))File.Delete(temp);}
   }
  }
 }
 bool renewing;long checkSession;
 void MaintainSession(){
  if(simulated.HasValue||renewing||ailyBusy||fetching||inboxBusy||tNow<checkSession)return;
  checkSession=tNow+60000;
  var a=agent;if(!a.Renewable||!a.SignedIn||a.validUntil>DateTime.UtcNow.AddMinutes(2))return;
  renewing=true;
  ThreadPool.QueueUserWorkItem(delegate{
   string notice=null;
   try{a.Access(null,true);}catch(Exception e){notice=Failure(e);}
   OnUI(delegate{renewing=false;if(agent==a&&notice!=null&&ChatOpen&&!ailyBusy)ailyState.Text=notice;});
  });
 }
 static int RefreshTest(){
  var path=Path.Combine("work","session-"+Guid.NewGuid().ToString("N")+".bin");
  try{
   var a=new Agent{app="cli_mock",secret="mock",botId="ou_mock",userToken="old",refreshToken="first",refreshUntil=DateTime.UtcNow.AddDays(1),testPath=path};
   int calls=0;
   a.fake=delegate(string route,object code){
    if(route!="refresh"||!object.Equals(code,"first"))throw new Exception();
    Interlocked.Increment(ref calls);
    return new Map{{"access_token","new"},{"refresh_token","second"},{"expires_in",7200},{"refresh_token_expires_in",604800}};
   };
   a.Save();if(!a.SignedIn)return 131;
   System.Threading.Tasks.Parallel.For(0,8,i=>{if(a.Access()!="new")throw new Exception();});
   if(calls!=1||a.refreshToken!="second"||!a.Renewable)return 132;
   var b=new JavaScriptSerializer().Deserialize<Agent>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)));
   b.testPath=path;if(!b.SignedIn||b.Access()!="new"||b.refreshToken!="second")return 133;
   var c=new Agent{app=b.app,secret=b.secret};c.KeepSession(b);if(!c.Renewable||c.Access()!="new")return 134;
   b.validUntil=DateTime.MinValue;b.fake=(route,code)=>new Map{{"error","temporarily_unavailable"}};
   try{b.Access();return 135;}catch(ApplicationException){}
   if(!b.Renewable)return 136;
   b.fake=(route,code)=>new Map{{"error","invalid_grant"}};
   try{b.Access();return 137;}catch(ApplicationException){}
   if(b.SignedIn||b.Renewable)return 138;
   return 0;
  }finally{if(File.Exists(path))File.Delete(path);}
 }
}
