$ErrorActionPreference='Stop'
$src=Split-Path $PSScriptRoot -Parent
$stage=Join-Path ([IO.Path]::GetTempPath()) ("Aizen-tests-"+[Guid]::NewGuid().ToString("N"))
[void][IO.Directory]::CreateDirectory($stage)
Push-Location $src
try{
Set-Location $src
$compiler=Join-Path $env:WinDir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 /platform:x64 /target:winexe /out:"$stage\Candidate.exe" tests\TestCandidate.cs
if($LASTEXITCODE){throw 'candidate compile'}
& $compiler /nologo /codepage:65001 /platform:x64 /target:exe /main:ReleaseTests /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:"$stage\ReleaseTests.exe" tests\ReleaseTests.cs Aizen.cs Setup.cs Distribution.cs Extras.cs GameSettings.cs SettingsPage.cs Dashboard.cs Coast.cs Updates.cs RuntimeHome.cs Dawn.cs White.cs ActivityBridge.cs SaveBackups.cs SupportReport.cs Sessions.cs /r:System.Net.Http.dll /r:lib\net462\Microsoft.Web.WebView2.Core.dll /r:lib\net462\Microsoft.Web.WebView2.WinForms.dll
if($LASTEXITCODE){throw 'test compile'}
& "$stage\ReleaseTests.exe" "$stage\Candidate.exe"
if($LASTEXITCODE){throw 'test failure'}
}finally{
    Pop-Location
    foreach($file in 'ReleaseTests.exe','Candidate.exe'){
        $path=Join-Path $stage $file
        if(Test-Path -LiteralPath $path){Remove-Item -LiteralPath $path}
    }
    [IO.Directory]::Delete($stage)
}
