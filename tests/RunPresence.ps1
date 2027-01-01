$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try{
$test=Join-Path $env:TEMP ("Aizen-presence-"+[Guid]::NewGuid().ToString("N")+".exe")
$compiler="$env:WinDir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:exe /main:PresenceTests /platform:x64 /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Net.Http.dll /r:lib\net462\Microsoft.Web.WebView2.Core.dll /r:lib\net462\Microsoft.Web.WebView2.WinForms.dll /out:$test tests\PresenceTests.cs Aizen.cs Setup.cs Distribution.cs Extras.cs GameSettings.cs SettingsPage.cs Dashboard.cs Coast.cs Updates.cs RuntimeHome.cs Dawn.cs White.cs ActivityBridge.cs SaveBackups.cs SupportReport.cs Sessions.cs
if($LASTEXITCODE){throw 'Compile failed'}
& $test
if($LASTEXITCODE){throw 'IPC tests failed'}
}finally{Pop-Location}
