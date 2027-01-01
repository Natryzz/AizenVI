param([string]$Saves,[string]$Logs)
# Optional: -Saves and -Logs also test copies of a real profile. The originals are only read.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
$test=Join-Path $env:TEMP ("Aizen-features-"+[Guid]::NewGuid().ToString("N")+".exe")
try{
$compiler="$env:WinDir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /codepage:65001 /target:exe /main:FeatureTests /platform:x64 /resource:Options.tsv,Options.tsv /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Net.Http.dll /r:lib\net462\Microsoft.Web.WebView2.Core.dll /r:lib\net462\Microsoft.Web.WebView2.WinForms.dll /out:$test tests\FeatureTests.cs Aizen.cs Setup.cs Distribution.cs Extras.cs GameSettings.cs SettingsPage.cs Dashboard.cs Coast.cs Updates.cs RuntimeHome.cs Dawn.cs White.cs ActivityBridge.cs SaveBackups.cs SupportReport.cs Sessions.cs
if($LASTEXITCODE){throw 'Compile failed'}
if($Saves -and $Logs){& $test $Saves $Logs}else{& $test}
if($LASTEXITCODE){throw 'Feature tests failed'}
}finally{Pop-Location;if(Test-Path -LiteralPath $test){Remove-Item -LiteralPath $test}}
