Push-Location -LiteralPath $PSScriptRoot
try {
New-Item -ItemType Directory -Force bin,work | Out-Null
$ErrorActionPreference='Stop'
$wpf='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$opts=@("/r:$wpf\UIAutomationClient.dll","/r:$wpf\UIAutomationTypes.dll","/r:$wpf\WindowsBase.dll",'/r:System.Web.Extensions.dll','/r:System.Security.dll','/resource:docs\Aily.md,AilyGuide','/resource:assets\seat-idles.png,seatIdles','/resource:assets\seated-phone.png,seatedPhone','/resource:assets\fling-balanced.png,airborne','/nologo','/target:winexe','/optimize+','/out:bin\Hifumi-3.25.exe','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
foreach($s in 0,1){
 $prefix=@('q','anime')[$s]
 $idle=@('hifumi-idle-v1','hifumi-C')[$s]
 $files=@("assets\$idle.png")
 foreach($a in 'smile','sojiro','phone','shy','peek','draw','sleep','wave'){$files+="assets\$prefix-$a.png"}
 foreach($a in 'one','both','ledge','life','code','sit','fall','desk'){$files+="assets\$prefix-$a.png"}
 for($i=0;$i -lt 17;$i++){$opts+="/resource:$($files[$i]),p$($s*32+$i)"}
}
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe @opts src\Hifumi.cs src\Panel.cs src\Motion.cs src\Life.cs src\Home.cs src\Tests.cs src\Codex.cs src\Completion.cs src\Input.cs src\Aily.cs src\Chat.cs src\Phone.cs src\Session.cs src\PhoneLayout.cs src\Feishu.cs src\Fall.cs src\Shake.cs src\Throw.cs src\UpgradeTests.cs
if($LASTEXITCODE){throw 'build failed'}
Get-Item bin\Hifumi-3.25.exe | Select-Object Length
} finally { Pop-Location }
