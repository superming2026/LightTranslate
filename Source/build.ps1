$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$libs=@('/nologo','/platform:x64','/codepage:65001','/optimize+','/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',"/r:$fw\WPF\UIAutomationClient.dll","/r:$fw\WPF\UIAutomationTypes.dll","/r:$fw\WPF\WindowsBase.dll",'/resource:worker.py,worker.py','/win32icon:app.ico')
$src=@("Main.cs","Panel.cs","Engine.cs","Field.cs","WeChat.cs","Startup.cs","Packages.cs")
& "$fw\csc.exe" @libs /target:winexe /out:..\LightTranslate.exe @src
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
if ($args -contains '-test') {
  & "$fw\csc.exe" @libs /target:exe /main:Light.Checks /out:Checks.exe @src Checks.cs
  if ($LASTEXITCODE -ne 0) {throw 'Test compilation failed'}
  if ($args.Length -gt 1) { & .\Checks.exe $args[1] } else { & .\Checks.exe }
  if ($LASTEXITCODE -ne 0) {throw 'Test failure'}
}
