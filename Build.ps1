$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$src=Join-Path $PSScriptRoot 'src\dashboard'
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
$art=[Drawing.Image]::FromFile("$PSScriptRoot\src\Vice.png");$small=New-Object Drawing.Bitmap 1440,810
$g=[Drawing.Graphics]::FromImage($small);$g.InterpolationMode='HighQualityBicubic';$g.DrawImage($art,0,0,1440,810);$g.Dispose();$art.Dispose()
$jpeg=[Drawing.Imaging.ImageCodecInfo]::GetImageEncoders()|Where-Object MimeType -eq 'image/jpeg'
$quality=New-Object Drawing.Imaging.EncoderParameters 1;$quality.Param[0]=New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality),([long]72)
$mem=New-Object IO.MemoryStream;$small.Save($mem,$jpeg,$quality);$small.Dispose()
$depth='html{--sunset:url(data:image/jpeg;base64,'+[Convert]::ToBase64String($mem.ToArray())+')}'+[IO.File]::ReadAllText("$src\depth.css")
$html=[IO.File]::ReadAllText("$PSScriptRoot\src\White.html").Replace('/*STYLE*/',$css).Replace('/*DEPTH*/',$depth).Replace('/*LOGO*/','data:image/png;base64,'+[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PSScriptRoot\src\Logo.png"))).Replace('/*GROUPS*/',($map|ConvertTo-Json -Depth 8 -Compress))
if($html.Length -gt 900000){throw 'Page too large'}
[IO.File]::WriteAllText("$PSScriptRoot\index.html",$html,[Text.UTF8Encoding]::new($false))
$resources=@('/resource:index.html,white.index.html','/resource:runtimes\win-x64\native\WebView2Loader.dll,white.WebView2Loader.dll','/resource:src\LICENSE.txt,white.Microsoft.txt','/resource:src\dashboard\LICENSE,white.GPL.txt','/resource:src\dashboard\fonts\OFL.txt,white.OFL.txt')
foreach($name in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll'){$resources+="/r:lib\net462\$name";$resources+="/resource:lib\net462\$name,white.$name"}
$resources+='/r:System.Net.Http.dll'

$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:WinDir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files=@('suspect-native.exe','AizenVI.ico','SDL3.dll','sdl3-license.txt','LICENSE','NOTICE.md','CREDITS.md','THIRD-PARTY-NOTICES.md','microsoft-d3d12-license.txt','README.md')
$resources+=@(foreach($name in $files){
    $path=if($name -eq 'README.md'){$name}elseif($name -eq 'AizenVI.ico'){"src\$name"}else{"runtime\$name"}
    if(!(Test-Path -LiteralPath $path)){throw "Missing $path. See BUILD.md"}
    "/resource:$path,bundle.$name"
})
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /optimize+ /win32icon:src\AizenVI.ico /resource:src\Skyline.gif,Skyline.gif /resource:src\Vice.png,Vice.png /resource:src\Title.png,Title.png /resource:src\Options.tsv,Options.tsv @resources /out:AizenVI-1.0.4-win-x64.exe src\*.cs
if($LASTEXITCODE){throw 'AizenVI build failed'}