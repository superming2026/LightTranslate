$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw=Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$libs=@('/nologo','/platform:x64','/codepage:65001','/optimize+','/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/r:$fw\WPF\UIAutomationClient.dll","/r:$fw\WPF\UIAutomationTypes.dll","/r:$fw\WPF\WindowsBase.dll",'/resource:engine.html,engine.html')
& "$fw\csc.exe" @libs /target:winexe /win32icon:app.ico /out:LightTranslate.exe Main.cs Field.cs Engine.cs
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
if ($args -contains '-test') {
  Get-Command node.exe -ErrorAction Stop | Out-Null
  & node.exe test-startup.cjs
  if ($LASTEXITCODE -ne 0) {throw 'Startup test failed'}
  & "$fw\csc.exe" @libs /target:exe /main:Light.Test /out:tests.exe Main.cs Field.cs Engine.cs Test.cs
  if ($LASTEXITCODE -ne 0) {throw 'Test compilation failed'}
  .\tests.exe
  if ($LASTEXITCODE -ne 0) {throw 'Test failure'}
  .\tests.exe read
  if ($LASTEXITCODE -ne 0) {throw 'Control test failure'}
}
