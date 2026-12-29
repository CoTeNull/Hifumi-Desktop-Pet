using System;
using System.IO;
using System.Drawing;
using System.Threading;

partial class Hifumi {
 static int UpgradeTest(){
  string dir=Path.GetFullPath(Path.Combine("work","upgrade-"+Guid.NewGuid()));
  Directory.CreateDirectory(dir);
  string path=Path.Combine(dir,"sample.xml");
  var now=DateTime.Now;
  using(var p=new Hifumi(true)){
   p.journal=path;
   p.life.Silent=true;
   p.life.Water=p.life.Chair=0;
   p.life.Tasks.Add(new Todo{Title="pending",Due=now.AddHours(-1)});
   p.life.Tasks.Add(new Todo{Title="finished",Due=now.AddHours(-2),Done=true});
   p.Store();p.Due(now);p.NotifyNext(now);
   if(p.life.Tasks[0].Notified)return 201;
  }
  using(var p=new Hifumi(true)){
   p.journal=path;p.LoadLife();
   if(!p.life.Silent||p.NextReminder(now)!=null)return 202;
   p.life.Silent=false;p.covered=true;
   if(p.NextReminder(now)!=null)return 203;
   p.covered=false;
   if(p.NextReminder(now)!=p.life.Tasks[0])return 204;
   p.simulated=Point.Empty;p.NotifyNext(now);p.simulated=null;p.Store();
   if(p.NextReminder(now)!=null||!p.life.Tasks[0].Notified)return 205;
   p.Store();
  }
  File.WriteAllText(path,"<Journal><Tasks>");
  using(var p=new Hifumi(true)){
   p.journal=path;p.LoadLife();
   if(p.life.Tasks.Count!=2||p.NextReminder(now)!=null||p.recoveryNotice==null)return 206;
   if(Directory.GetFiles(dir,"sample.xml.damaged-*").Length!=1)return 207;
   p.simulated=Point.Empty;
   p.life.End=now.AddHours(-7);p.Due(now);p.Due(now);
   if(p.life.End!=DateTime.MinValue||p.life.Rest||p.life.Completed!=1)return 208;
   p.life.End=now.AddMinutes(-2);p.Due(now);
   if(!p.life.Rest||p.life.End!=now.AddMinutes(3))return 209;
   p.StopFocus();p.previewTime=40000;p.idleMs=65000;
   if(p.RestInterval()!=96)return 210;
   p.life.Eco=false;if(p.RestInterval()!=48)return 211;
   p.life.Eco=true;p.asleep=true;if(p.RestInterval()!=180)return 212;
   p.KeyboardActivity();if(p.RestInterval()!=48)return 213;
  }
  var utc=DateTime.UtcNow;
  string id=Guid.NewGuid().ToString(), log=Path.Combine(dir,"rollout-"+id+".jsonl");
  Func<string,string> ev=kind=>"{\"timestamp\":\""+utc.AddSeconds(1).ToString("o")+"\",\"type\":\"event_msg\",\"payload\":{\"type\":\""+kind+"\",\"turn_id\":\""+id+"\"}}\n";
  for(int i=0;i<80;i++)File.WriteAllText(Path.Combine(dir,"rollout-"+Guid.NewGuid()+".jsonl"),"{}\n");
  using(var tracker=new Tracker(dir,utc)){
   tracker.Poll();File.WriteAllText(log,ev("task_started"));
   int retry=0;
   while(tracker.Poll().count!=1){if(++retry>60)return 214;Thread.Sleep(50);}
   File.AppendAllText(log,ev("task_complete"));
   if(tracker.Poll().done.Count!=1||tracker.Poll().done.Count!=0)return 215;
  }
  return 0;
 }
}
