$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$src=Join-Path $PSScriptRoot 'dashboard'
$css=(@('theme.css','style.css','shell.css','redesign.css','vram-fit.css','mods.css','pages/settings/settings.css')|ForEach-Object {[IO.File]::ReadAllText("$src\$_")}) -join [char]10
foreach($font in 'archivo-latin','archivo-italic-latin'){
 $css=$css.Replace("./fonts/$font.woff2","data:font/woff2;base64,"+[Convert]::ToBase64String([IO.File]::ReadAllBytes("$src\fonts\$font.woff2")))
}
$sections=[IO.File]::ReadAllText("$src\pages\settings\sections.ts")
$map=[ordered]@{}
foreach($m in [regex]::Matches($sections,'(?ms)^  (graphics|display|controls|game|launcher|advanced): \[(.*?)^  \],')){
 $k=$m.Groups[1].Value;$map[$k]=[ordered]@{}
 foreach($g in [regex]::Matches($m.Groups[2].Value,"\['([^']+)', \[([^\]]*)\]\]")){
  $map[$k][$g.Groups[1].Value]=@($g.Groups[2].Value.Replace("'","") -split ', ')
 }
}
if($map.Count -ne 6){throw 'Invalid groups'}
# The backdrop is small on purpose: the whole page has to stay well below the 2 MB that NavigateToString takes.
Add-Type -AssemblyName System.Drawing
$art=[Drawing.Image]::FromFile("$PSScriptRoot\Vice.png");$small=New-Object Drawing.Bitmap 1440,810
$g=[Drawing.Graphics]::FromImage($small);$g.InterpolationMode='HighQualityBicubic';$g.DrawImage($art,0,0,1440,810);$g.Dispose();$art.Dispose()
$jpeg=[Drawing.Imaging.ImageCodecInfo]::GetImageEncoders()|Where-Object MimeType -eq 'image/jpeg'
$quality=New-Object Drawing.Imaging.EncoderParameters 1;$quality.Param[0]=New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality),([long]72)
$mem=New-Object IO.MemoryStream;$small.Save($mem,$jpeg,$quality);$small.Dispose()
$depth='html{--sunset:url(data:image/jpeg;base64,'+[Convert]::ToBase64String($mem.ToArray())+')}'+[IO.File]::ReadAllText("$src\depth.css")
$html=[IO.File]::ReadAllText("$PSScriptRoot\White.html").Replace('/*STYLE*/',$css).Replace('/*DEPTH*/',$depth).Replace('/*LOGO*/','data:image/png;base64,'+[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\Logo.png"))).Replace('/*GROUPS*/',($map|ConvertTo-Json -Depth 8 -Compress))
if($html.Length -gt 900000){throw 'Page too large'}
[IO.File]::WriteAllText("$PSScriptRoot\index.html",$html,[Text.UTF8Encoding]::new($false))
$resources=@('/resource:index.html,white.index.html','/resource:runtimes\win-x64\native\WebView2Loader.dll,white.WebView2Loader.dll','/resource:LICENSE.txt,white.Microsoft.txt','/resource:dashboard\LICENSE,white.GPL.txt','/resource:dashboard\fonts\OFL.txt,white.OFL.txt')
foreach($name in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll'){$resources+="/r:lib\net462\$name";$resources+="/resource:lib\net462\$name,white.$name"}
$resources+='/r:System.Net.Http.dll'

$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:WinDir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files=@('suspect-native.exe','AizenVI.ico','SDL3.dll','sdl3-license.txt','LICENSE','NOTICE.md','CREDITS.md','THIRD-PARTY-NOTICES.md','microsoft-d3d12-license.txt','README.md')
$resources+=@(foreach($name in $files){
    $path=if($name -in 'AizenVI.ico','README.md'){$name}else{"runtime\$name"}
    if(!(Test-Path -LiteralPath $path)){throw "Missing $path. See BUILD.md"}
    "/resource:$path,bundle.$name"
})
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /optimize+ /win32icon:AizenVI.ico /resource:Skyline.gif,Skyline.gif /resource:Vice.png,Vice.png /resource:Title.png,Title.png /resource:Options.tsv,Options.tsv @resources /out:AizenVI-1.0.4-win-x64.exe Aizen.cs Setup.cs Distribution.cs Extras.cs GameSettings.cs SettingsPage.cs Dashboard.cs Coast.cs Updates.cs RuntimeHome.cs Dawn.cs ActivityBridge.cs SaveBackups.cs SupportReport.cs White.cs Sessions.cs
if($LASTEXITCODE){throw 'AizenVI build failed'}