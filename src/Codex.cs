using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
partial class Hifumi {
 class Tracker : IDisposable {
  internal class CursorState {
   internal long offset;
   internal byte[] prefix=new byte[640];
   internal int used;
   internal string active;
   internal DateTime since,activity;
  }
  public class Result {
   public Dictionary<string,DateTime> times=new Dictionary<string,DateTime>();
   public List<string> done=new List<string>();
   public int count;public bool available,failed;
   public string running;
  }
  readonly string root;
  readonly Dictionary<string,CursorState> files=new Dictionary<string,CursorState>(StringComparer.OrdinalIgnoreCase);
  readonly byte[] buffer=new byte[65536];
  readonly DateTime opened;
  DateTime discover;
  readonly object gate=new object();
  readonly HashSet<string> changes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<string> hot=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  FileSystemWatcher events;
  volatile bool disposed;
  bool rescan;
  void Changed(object sender,FileSystemEventArgs e){
   lock(gate){if(!disposed)changes.Add(e.FullPath);}
  }
  void ListenForChanges(){
   lock(gate){
    if(disposed||events!=null)return;
    var watch=new FileSystemWatcher(root,"rollout-*.jsonl");
    try{
     watch.IncludeSubdirectories=true;
     watch.NotifyFilter=NotifyFilters.Size|NotifyFilters.LastWrite|NotifyFilters.FileName;
     watch.Created+=Changed;watch.Deleted+=Changed;watch.Changed+=Changed;
     watch.Renamed+=(s,e)=>{lock(gate){changes.Add(e.OldFullPath);changes.Add(e.FullPath);}};
     watch.Error+=(s,e)=>{lock(gate)rescan=true;};
     watch.EnableRaisingEvents=true;events=watch;
    }catch{watch.Dispose();}
   }
  }
  public void Dispose(){
   FileSystemWatcher old;
   lock(gate){disposed=true;old=events;events=null;changes.Clear();}
   if(old!=null)old.Dispose();
  }
  static Regex name=new Regex(@"-([a-fA-F0-9-]{36})\.jsonl$");
  static Regex entry=new Regex("^\\{\\s*\"timestamp\"\\s*:\\s*\"([^\"]+)\"[^{}]{0,100}\"type\"\\s*:\\s*\"event_msg\"\\s*,\\s*\"payload\"\\s*:\\s*\\{\\s*\"type\"\\s*:\\s*\"(task_started|task_complete|turn_aborted|turn_failed|task_failed)\"");
  static Regex turn=new Regex("\"turn_id\"\\s*:\\s*\"([0-9a-fA-F-]{36})\"");
  public Tracker(string dir,DateTime utc){root=Path.GetFullPath(dir);opened=utc;}
  void Parse(CursorState f,string thread,Result output){
   if(f.used<65||f.prefix[0]!=123)return;
   // Only inspect the event envelope. No JSON bodies or messages are deserialized.
   var header=Encoding.UTF8.GetString(f.prefix,0,Math.Min(f.used,200));
   var m=entry.Match(header);if(!m.Success)return;
   DateTime dt;
   if(!DateTime.TryParse(m.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out dt))return;
   dt=dt.ToUniversalTime();
   var id=turn.Match(Encoding.UTF8.GetString(f.prefix,0,f.used)).Groups[1].Value;
   string kind=m.Groups[2].Value;
   if(kind=="task_started"){f.active=id;f.since=dt;f.activity=dt;return;}
   if(f.active==null||id!=""&&f.active!=""&&f.active!=id)return;
   f.active=null;
   if(kind=="task_complete"&&dt>=opened){output.times[thread]=dt;output.done.Add(thread);}
  }
  void ReadNew(string path,CursorState f,string thread,Result output){
   using(var io=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    long end=io.Length;
    if(end<f.offset){f.offset=0;f.used=0;f.active=null;}
    if(end==f.offset)return;if(f.offset>0)f.activity=DateTime.UtcNow;
    io.Position=f.offset;
    while(io.Position<end){
     int n=io.Read(buffer,0,(int)Math.Min(end-io.Position,buffer.Length));if(n==0)break;
     for(int pos=0;pos<n;){
      int e=Array.IndexOf(buffer,(byte)10,pos,n-pos);
      int take=Math.Min(f.prefix.Length-f.used,(e==-1?n:e)-pos);
      if(take>0){Buffer.BlockCopy(buffer,pos,f.prefix,f.used,take);f.used+=take;}
      if(e<0)break;
      Parse(f,thread,output);f.used=0;pos=e+1;
     }
     f.offset=io.Position;
    }
   }
  }
  public Result Poll(){
   var output=new Result();var now=DateTime.UtcNow;var latest=DateTime.MinValue;
   if(disposed||!Directory.Exists(root))return output;
   output.available=true;
   ListenForChanges();
   var paths=new HashSet<string>(hot,StringComparer.OrdinalIgnoreCase);
   bool full;
   lock(gate){
    paths.UnionWith(changes);changes.Clear();
    full=now>=discover||rescan;rescan=false;
   }
   // Watch for writes, retain active sessions, and periodically reconcile missed events.
   if(full){
    discover=now.AddSeconds(events==null?2:30);
    paths.UnionWith(files.Keys);
    try{
     foreach(string path in Directory.EnumerateFiles(root,"rollout-*.jsonl",SearchOption.AllDirectories)){
      if(disposed)return output;
      paths.Add(path);
     }
    }catch(IOException){output.failed=true;}catch(UnauthorizedAccessException){output.failed=true;}
   }
   hot.Clear();
   foreach(string path in paths){
    if(disposed)return output;
    string thread=name.Match(path).Groups[1].Value;Guid guid;
    if(!Guid.TryParseExact(thread,"D",out guid))continue;
    try{
     var info=new FileInfo(path);
     if(!info.Exists){files.Remove(path);continue;}
     CursorState f;
     if(!files.TryGetValue(path,out f)){
      f=new CursorState();files.Add(path,f);
      if(info.LastWriteTimeUtc<opened.AddDays(-1))f.offset=info.Length;
     }
     if(info.Length!=f.offset)ReadNew(path,f,thread,output);
     if(f.active!=null&&f.activity>now.AddMinutes(-60)){
      output.count++;if(f.since>=latest){latest=f.since;output.running=thread;}
      hot.Add(path);
     }else if(info.LastWriteTimeUtc>now.AddSeconds(-3)&&(f.used>0||files.Count<64))hot.Add(path);
    }catch(IOException){output.failed=true;hot.Add(path);}catch(UnauthorizedAccessException){output.failed=true;}
   }
   output.done.Sort((a,b)=>output.times[a].CompareTo(output.times[b]));return output;
  }
 }
 static string SessionRoot(){
  string dir=Environment.GetEnvironmentVariable("CODEX_HOME");
  if(string.IsNullOrEmpty(dir))dir=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
  return Path.Combine(dir,"sessions");
 }
 Tracker watcher;int polling;
 int jobs;string currentThread,latestDone;
 bool connected,readError,checking;
 long celebrate;
 Queue<string> finished=new Queue<string>();
 bool Working{get{return life.LinkCodex&&jobs>0;}}
 bool ClickCodex{get{return life.LinkCodex&&(Working||Pending||life.AlwaysOpen);}}
 string CodeStatus(){
  if(!life.LinkCodex)return "联动已关闭";
  if(checking)return "检查本地任务…";
  if(Pending)return life.Results.Count+" 条完成  ·  查看结果";
  if(Working)return "正在思考  ·  "+jobs+" 个任务";
  if(!connected||readError)return "暂时无法读取任务";

  return "等待任务";
 }
 void ToggleLink(){
  if(watcher!=null)watcher.Dispose();
  watcher=life.LinkCodex?new Tracker(SessionRoot(),DateTime.UtcNow):null;
  checking=life.LinkCodex;connected=readError=false;jobs=0;currentThread=latestDone=null;celebrate=0;finished.Clear();HideSpeech();RefreshResult();
  if(watcher!=null)Scan();
 }
 void Scan(){
  var track=watcher;if(track==null||Interlocked.Exchange(ref polling,1)!=0)return;
  ThreadPool.QueueUserWorkItem(delegate{
   Tracker.Result result;
   try{result=track.Poll();}catch{result=new Tracker.Result{failed=true};}
   try{BeginInvoke((Action)delegate{Interlocked.Exchange(ref polling,0);if(watcher==track&&!IsDisposed)UpdateLink(result);});}
   catch(InvalidOperationException){Interlocked.Exchange(ref polling,0);}
  });
 }
 void UpdateLink(Tracker.Result r){
  checking=false;connected=r.available;readError=r.failed;
  if(r.count>0&&jobs==0)celebrate=0;
  jobs=r.count;currentThread=r.running;
  foreach(string id in r.done)finished.Enqueue(id);
  if(panel!=null&&panel.Visible)panel.Invalidate();
 }
 void TellDone(){
  bool added=false;
  while(finished.Count>0){
   string id=finished.Dequeue();Guid g;
   if(Guid.TryParseExact(id,"D",out g)){life.Results.Remove(id);life.Results.Insert(0,id);latestDone=id;chatFirst=false;added=true;}
  }
  if(added){Store();announceResult=true;}
  if(announceResult&&Pending&&!life.Silent&&!covered&&!down){
   announceResult=false;celebrate=tNow+5200;
   if(!simulated.HasValue){
    if(life.Sound)System.Media.SystemSounds.Asterisk.Play();
    if(hidden)tray.ShowBalloonTip(8000,life.Name,"Codex 任务完成，点击查看结果。",ToolTipIcon.Info);
   }
  }
  RefreshResult();
 }
 static string Link(string id){Guid g;return Guid.TryParseExact(id,"D",out g)?"codex://threads/"+g.ToString("D"):"codex://launch";}
 string TargetThread{get{return Pending?life.Results[0]:currentThread??latestDone;}}
 void OpenCodex(){
  string id=TargetThread;
  try{Process.Start(new ProcessStartInfo(Link(id)){UseShellExecute=true});}
  catch{
   if(id!=null){Say("未能打开对应对话，已保留提醒。");return;}
   try{Process.Start("explorer.exe",@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App");}
   catch{Say("没有找到 Codex，请检查安装。");return;}
  }
  ConfirmResult();
 }
 int ActivityPose{get{
  if(PhoneActive)return 3;
  if(Typing)return 17;
  if(Seated||dropped){
   if(Working||ailyBusy)return 6;
   if(Laptop)return 17;
   return tNow<ailyNotice||fixedPose==3?3:18;
  }
  return tNow<celebrate?1:asleep?(tNow<sleepAt?7:15):tNow<ailyNotice?3:Working||ailyBusy?6:Laptop?17:pose;
 }}
 int DisplayPose {get{int care=CarePose;if(care>=0)return care;return dropped?DropPose(tNow):Seated?SeatPose:ActivityPose;}}
 void Progress(Graphics g,int w,int h,long t,bool dock){
  var old=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  float x=dock?w*.5f:w*(style==0?.615f:.574f),y=dock?h*.5f:h*(style==0?.486f:.33f);
  float unit=dock?Math.Min(w,h)*.086f:h*.019f;
  if(!dock&&DisplayPose==25){x=w*.69f;y=h*(style==0?.75f:.76f);}
  if(!dock&&Working&&!Typing){x=w*.80f;y=h*(DisplayPose==26?.35f:.11f);unit=h*.026f;}
  if(dock||!Typing){using(var bg=new SolidBrush(Color.FromArgb(220,60,45,72)))g.FillEllipse(bg,x-unit*2.6f,y-unit*1.36f,unit*5.2f,unit*2.72f);}
  for(int i=-1;i<=1;i++){
   float f=(float)(.5+.5*Math.Cos(t*(Typing?.019:.007)-i*1.8));
   float rad=unit*(.29f+.16f*f);
   using(var br=new SolidBrush(Color.FromArgb((int)(146+109*f),255,228,247)))g.FillEllipse(br,x+i*unit*1.48f-rad,y-rad-f*unit*.6f,2*rad,2*rad);
  }g.Restore(old);
 }
}
