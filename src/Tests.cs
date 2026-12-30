using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
partial class Hifumi {
 static int LinkTest(){
  Application.EnableVisualStyles();
  var local=new Tracker(SessionRoot(),DateTime.UtcNow);var status=local.Poll();local.Dispose();
  File.WriteAllText("work/observed.txt","accessible="+status.available+" running="+status.count+" currentThread="+(status.running==Environment.GetEnvironmentVariable("CODEX_THREAD_ID"))+" oldAlerts="+status.done.Count);
  string dir="work/test-"+Guid.NewGuid();Directory.CreateDirectory(dir);
  string id=Guid.NewGuid().ToString(),other=Guid.NewGuid().ToString();
  string a=Path.Combine(dir,"rollout-test-"+id+".jsonl"),b=Path.Combine(dir,"rollout-test-"+other+".jsonl");
  var now=DateTime.UtcNow;
  Func<string,int,string> ev=(kind,n)=>"{\"timestamp\":\""+now.AddSeconds(n).ToString("o")+"\",\"ordinal\":123,\"type\":\"event_msg\",\"payload\":{\"type\":\""+kind+"\",\"turn_id\":\""+id+"\"}}\n";
  File.WriteAllText(a,ev("task_started",-2)+ev("task_complete",-1));File.WriteAllText(b,"");
  var tr=new Tracker(dir,now);var r=tr.Poll();if(r.done.Count!=0||r.count!=0)return 10;
  File.AppendAllText(a,ev("task_started",1));File.AppendAllText(b,ev("task_started",2));r=tr.Poll();if(r.count!=2||r.running!=other)return 11;
  File.AppendAllText(b,ev("turn_aborted",3));r=tr.Poll();if(r.done.Count!=0||r.count!=1||r.running!=id)return 12;
  using(var app=new Hifumi(true)){
   app.simulated=Point.Empty;app.center=new Point(500,500);app.UpdateLink(r);
   if(!app.ClickCodex||app.DisplayPose!=6)return 13;
   app.previewTime=0;app.KeyboardActivity();if(app.DisplayPose!=17)return 30;
   app.previewTime=1000;app.KeyboardActivity();app.previewTime=2799;if(app.DisplayPose!=17)return 31;
   app.previewTime++;if(app.DisplayPose!=6)return 32;
   app.life.FollowTyping=false;app.KeyboardActivity();if(app.DisplayPose!=6)return 33;
   app.life.FollowTyping=true;if(!app.Listen(true)||!app.Listen(false))return 34;
   using(var panel=new Settings(app))using(var img=new Bitmap(panel.Width,panel.Height)){
    panel.DrawToBitmap(img,panel.ClientRectangle);img.Save("work/main30.png",System.Drawing.Imaging.ImageFormat.Png);
    panel.looks=true;panel.DrawToBitmap(img,panel.ClientRectangle);img.Save("work/looks30.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   using(var sheet=new Bitmap(780,300))using(var g=Graphics.FromImage(sheet)){
    g.Clear(Color.LavenderBlush);app.scale=2;
    for(int k=0;k<2;k++)for(int j=0;j<2;j++){
     app.style=k;app.previewTime=1000+k*1000+j*310;app.typingUntil=0;if(j==0)app.KeyboardActivity();app.previous=-1;Rectangle rect;
     using(var frame=app.Frame(out rect))g.DrawImageUnscaled(frame,k*390+j*194-12,12);
    }
    sheet.Save("work/typing25.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   string end=ev("task_complete",4);File.AppendAllText(a,end.Substring(0,70));if(tr.Poll().count!=1)return 14;
   File.AppendAllText(a,end.Substring(70));app.UpdateLink(tr.Poll());app.TellDone();
   if(app.DisplayPose!=1||app.latestDone!=id||!app.ClickCodex||tr.Poll().done.Count!=0||Link(id)!="codex://threads/"+id)return 15;
   app.previewTime+=86400000;app.TellDone();if(!app.ClickCodex||!app.ShouldDisplayResult)return 16;
   app.UpdateLink(new Tracker.Result{count=1,running=other,available=true});
   if(!app.Pending||app.life.Results[0]!=id)return 37;
   app.life.Silent=true;app.TellDone();if(!app.Pending||app.ShouldDisplayResult)return 38;
   app.life.Silent=false;app.covered=true;if(!app.Pending||app.ShouldDisplayResult)return 39;
   app.covered=false;app.HideSpeech();app.Normal();if(!app.ShouldDisplayResult)return 40;
   app.finished.Enqueue(other);app.TellDone();if(app.life.Results.Count!=2)return 41;
   using(var ms=new MemoryStream()){xml.Serialize(ms,app.life);ms.Position=0;app.life=(Journal)xml.Deserialize(ms);}
   if(!app.Pending||app.life.Results[0]!=other||!IsCodexDesktop("ChatGPT")||!IsCodexDesktop("codex")||IsCodexDesktop("Chrome"))return 42;
   app.ConfirmResult();if(!app.Pending||app.life.Results[0]!=id)return 43;
   app.ConfirmResult();if(app.Pending)return 44;
   app.UpdateLink(new Tracker.Result{count=0,available=true});if(app.ClickCodex||app.TargetThread!=other)return 45;
   app.WatchResults(true);if(!app.watchClicks)return 46;app.WatchResults(false);
   using(var badge=new Speech{Clickable=true}){
    badge.Location=new Point(-10000,-10000);badge.Line("Codex 任务完成 · 查看结果");badge.Show();badge.Refresh();
    using(var pic=new Bitmap(badge.Width,badge.Height)){badge.DrawToBitmap(pic,badge.ClientRectangle);pic.Save("work/notice.png",System.Drawing.Imaging.ImageFormat.Png);}
   }
   tr.Dispose();app.life.LinkCodex=false;app.KeyboardActivity();if(app.DisplayPose!=17)return 35;
   app.previewTime+=1801;if(app.DisplayPose!=app.pose)return 36;
  }return 0;
 }
 static int AutoTest(){
  using(var p=new Hifumi(true)){
   p.area=new Rectangle(0,0,1920,1080);p.simulated=Point.Empty;
   foreach(int skin in new[]{0,1})foreach(int activity in new[]{0,1,2}){
    p.style=skin;p.life.Activity=activity;p.center=new Point(888,455);var initial=p.center;p.Flash(8,3000);int reactions=0;
    for(int k=0;k<200;k++){p.Live(p.until+1);if(p.center!=initial||p.pose>=17)return 51;if(p.pose!=0)reactions++;}
    if(reactions==0)return 52;
   }
  }return 0;
 }
 static int LifeTest(){
  Application.EnableVisualStyles();
  using(var p=new Hifumi(true)){
   p.area=new Rectangle(0,0,1600,900);p.center=new Point(800,600);p.simulated=new Point(10,10);
   using(var sheet=new Bitmap(640,418))using(var g=Graphics.FromImage(sheet)){
    g.Clear(Color.LavenderBlush);
    for(int i=0;i<2;i++){p.style=i;for(int j=0;j<4;j++){var b=p.Sprite(13+j);g.DrawImage(b,j*160,6+i*207,160,192);}}
    sheet.Save("work/mvp-sprites.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   using(var bl=new Bitmap(800,480))using(var pens=Graphics.FromImage(bl)){pens.Clear(Color.LavenderBlush);pens.DrawImageUnscaled(p.Blink(0),0,0);pens.DrawImageUnscaled(p.Blink(1),400,0);bl.Save("work/eyes.png",System.Drawing.Imaging.ImageFormat.Png);}
   using(var h=new Home(p)){h.StartPosition=FormStartPosition.Manual;h.Location=new Point(-12000,-12000);h.ShowInTaskbar=false;h.Show();
    for(int i=0;i<4;i++){h.Page(i);h.Refresh();using(var b=new Bitmap(h.Width,h.Height)){h.DrawToBitmap(b,new Rectangle(0,0,h.Width,h.Height));b.Save("work/home"+i+".png",System.Drawing.Imaging.ImageFormat.Png);}}
   }
   p.BeginFocus(false);if(!p.IsFocusing||p.pose!=18)return 14;
   p.PauseFocus();if(!p.life.Paused||p.LeftSeconds()<1490)return 15;p.PauseFocus();
   var task=new Todo{Title="检查",Due=DateTime.Now.AddMinutes(1)};p.life.Tasks.Add(task);
   p.life.Drink=p.life.Stand=DateTime.Now;
   p.Due(DateTime.Now.AddMinutes(2));if(task.Notified||p.NextReminder(DateTime.Now.AddMinutes(2))!=task)return 16;
   p.NotifyNext(DateTime.Now.AddMinutes(2));if(!task.Notified||p.NextReminder(DateTime.Now.AddMinutes(2))!=null)return 47;
   p.Due(p.life.End);if(!p.life.Rest||p.life.Coins!=25||p.notes.Count!=1)return 17;
   p.Due(p.life.End);if(p.life.End!=DateTime.MinValue||p.life.Completed!=1)return 18;
   p.Complete(task);p.Complete(task);p.Complete(task);if(p.life.Coins!=28)return 19;
   p.Snack();if(p.life.Coins!=25||p.pose!=13)return 20;
   using(var stream=new MemoryStream()){xml.Serialize(stream,p.life);stream.Position=0;var j=(Journal)xml.Deserialize(stream);if(!j.Tasks[0].Done||j.Bond!=5)return 21;}
   p.Tap();p.Tap();p.Tap();p.Tap();if(p.pose!=14)return 22;
   for(int s=0;s<2;s++){
    p.style=s;for(int i=0;i<17;i++){if(i>=9&&i<13)continue;p.pose=i;Rectangle r;using(var frame=p.Frame(out r))if(frame.Width<100)return 23;}
   }
   p.fixedPose=18;p.previewTime=20000;p.Live(p.tNow);
   using(var sheet=new Bitmap(600,480))using(var g=Graphics.FromImage(sheet)){
    g.Clear(Color.LavenderBlush);
    for(int i=0;i<2;i++){
     p.previewTime=p.idleNext;p.Live(p.tNow);int id=p.DisplayPose;
     if(id!=Daydream&&id!=PlaySojiro||p.TapLine(false)==p.TapLine(false))return 184;
     for(int skin=0;skin<2;skin++){
      p.style=skin;
      g.DrawImage(p.Sprite(18),0,skin*240,200,240);
      g.DrawImage(p.Sprite(id),(id-Daydream+1)*200,skin*240,200,240);
      Rectangle r;using(var b=p.Frame(out r)){}p.previewTime+=350;using(var b=p.Frame(out r)){}
     }
     p.previewTime=p.idleEnd;p.Live(p.tNow);if(p.DisplayPose!=18)return 185;
    }
    sheet.Save("work/seat-idles-preview.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   p.life.ShakeSit=true;p.HoldSeat(p.tNow,false);p.previewTime=p.idleNext;p.Live(p.tNow);
   if(p.DisplayPose<Daydream)return 186;
   p.KeyboardActivity();p.Live(p.tNow);if(p.DisplayPose!=25||p.idleEnd!=0)return 187;
  }
  return 0;
 }
}
