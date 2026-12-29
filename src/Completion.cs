using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
partial class Hifumi {
 Speech resultBubble;
 bool watchClicks,announceResult;
 bool Pending { get{return life.LinkCodex&&life.Results.Count>0;} }
 bool ShowChatResult{get{return unread>0&&(chatFirst||!Pending);}}
 void OpenResult(){if(ShowChatResult)OpenAily();else if(Pending)OpenCodex();}
 bool ShouldDisplayResult { get{return (Pending||unread>0)&&!life.Silent&&!hidden&&!covered;} }
 void PositionResult(Rectangle r){
  if(resultBubble==null||!ShouldDisplayResult)return;
  int w=resultBubble.Width,h=resultBubble.Height;
  int x=Clip(r.Left+(r.Width-w)/2,area.Left,area.Right-w);
  int y=r.Top-h-7;
  if(y<area.Top)y=r.Bottom+7;
  var pt=new Point(x,Clip(y,area.Top,area.Bottom-h));
  if(resultBubble.Location!=pt)resultBubble.Location=pt;
 }
 void RefreshResult(){
  if(Pending&&latestDone==null)latestDone=life.Results[0];
  if(simulated.HasValue)return;
  WatchResults(Pending);
  if(!ShouldDisplayResult){
   if(resultBubble!=null&&resultBubble.Visible)resultBubble.Hide();
   return;
  }
  if(resultBubble==null){
   resultBubble=new Speech{Clickable=true,Cursor=Cursors.Hand,BackColor=Color.FromArgb(255,243,248)};
   resultBubble.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)OpenResult();};
  }
  var title=life.Results.Count==1?"Codex 任务完成":"Codex 有 "+life.Results.Count+" 条结果";
  string msg=ShowChatResult?"日富美有新回复 · 查看对话":title+" · 查看对话";
  if(resultBubble.Text!=msg)resultBubble.Line(msg);
  if(resultBubble.TopMost!=life.Pin)resultBubble.TopMost=life.Pin;
  PositionResult(Actual());
  if(!resultBubble.Visible)resultBubble.Show();
 }
 void ConfirmResult(){
  if(!Pending)return;
  life.Results.RemoveAt(0);celebrate=0;announceResult=false;
  Store();RefreshResult();
  if(panel!=null&&panel.Visible)panel.Invalidate();
 }
 // Only watch left-button presses while there is an unread result.
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flags);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr h,uint command,byte[] bytes,ref uint size,uint header);
 readonly byte[] noticeBuffer=new byte[64];
 void WatchResults(bool enable){
  if(enable==watchClicks)return;
  var d=new DeviceNotice{page=1,usage=2,flags=enable?0x100u:1u,target=enable?Handle:IntPtr.Zero};
  if(RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(DeviceNotice))))watchClicks=enable;
 }
 static bool IsCodexDesktop(string process){
  return string.Equals(process,"Codex",StringComparison.OrdinalIgnoreCase)||string.Equals(process,"ChatGPT",StringComparison.OrdinalIgnoreCase);
 }
 void HandleActivity(IntPtr h){
  uint header=(uint)(8+2*IntPtr.Size),size=header;
  if(GetRawInputData(h,0x10000005,noticeBuffer,ref size,header)!=header)return;
  int kind=BitConverter.ToInt32(noticeBuffer,0);
  if(kind==1){if(listening)KeyboardActivity();return;}
  if(kind!=0||!Pending||down||drag)return;
  size=(uint)noticeBuffer.Length;
  uint n=GetRawInputData(h,0x10000003,noticeBuffer,ref size,header);
  if(n==uint.MaxValue||n<header+6||(noticeBuffer[header+4]&1)==0)return;
  // Use the window under the press, even if it was already active.
  var hwnd=GetAncestor(WindowFromPoint(Cursor.Position),2);
  uint id;if(hwnd==IntPtr.Zero||GetWindowThreadProcessId(hwnd,out id)==0)return;
  try{using(var proc=Process.GetProcessById((int)id))if(IsCodexDesktop(proc.ProcessName))ConfirmResult();}
  catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
 }
}
