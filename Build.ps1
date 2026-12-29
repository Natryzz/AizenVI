$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:WinDir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files=@('suspect-native.exe','AizenVI.ico','SDL3.dll','sdl3-license.txt','LICENSE','NOTICE.md','CREDITS.md','THIRD-PARTY-NOTICES.md','microsoft-d3d12-license.txt','README.md')
$resources=foreach($name in $files){
    $path=if($name -in 'AizenVI.ico','README.md'){$name}else{"runtime\$name"}
    if(!(Test-Path -LiteralPath $path)){throw "Missing $path. See BUILD.md"}
    "/resource:$path,bundle.$name"
}
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /optimize+ /win32icon:AizenVI.ico /resource:Skyline.gif,Skyline.gif /resource:Vice.png,Vice.png /resource:Title.png,Title.png /resource:Options.tsv,Options.tsv @resources /out:AizenVI-1.0.2-win-x64.exe Aizen.cs Setup.cs Distribution.cs Extras.cs GameSettings.cs SettingsPage.cs Dashboard.cs Coast.cs Updates.cs RuntimeHome.cs
if($LASTEXITCODE){throw 'AizenVI build failed'}