$ErrorActionPreference="Stop"
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
if ((Get-Location).Drive.Name -ne "D") {throw "Extract the project to drive D before building."}
New-Item -ItemType Directory -Path 'build\temp' -Force | Out-Null
$env:TEMP=$env:TMP=(Resolve-Path 'build\temp').Path
$fx="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("System.dll","System.Core.dll","System.Security.dll","System.Xml.dll","System.Web.Extensions.dll","System.Net.Http.dll","System.Drawing.dll","System.Windows.Forms.dll","System.Xaml.dll","WPF\PresentationFramework.dll","WPF\WindowsBase.dll","WPF\PresentationCore.dll") | ForEach-Object {"/r:$fx\$_"}
$libs=(Get-Content -LiteralPath src\deps.lock.json -Raw | ConvertFrom-Json) | ForEach-Object {
  $file = Join-Path build (Split-Path -Leaf $_.assembly)
  if (!(Test-Path -LiteralPath $file)) {throw "Run Python src/deps.py first."}
  Get-Item -LiteralPath $file
} | ForEach-Object {"/r:$($_.FullName)";"/resource:$($_.FullName),$($_.Name)"}
$extra=@()
if(Test-Path -LiteralPath 'tools\cloudflared.exe'){
  if((Get-FileHash -LiteralPath 'tools\cloudflared.exe').Hash -ne 'D0E5EA55D46D0D28E5B55029F5A960B08751594634EB75E43652AEEB0082BCBA'){throw 'cloudflared SHA-256 mismatch'}
  $src=[IO.File]::OpenRead((Resolve-Path 'tools\cloudflared.exe').Path)
  try {
    $target=[IO.File]::Create((Join-Path (Get-Location).Path 'build\cloudflared.gz'))
    try {
      $gzip=[IO.Compression.GZipStream]::new($target,[IO.Compression.CompressionMode]::Compress)
      try {$src.CopyTo($gzip)} finally {$gzip.Dispose()}
    } finally {$target.Dispose()}
  } finally {$src.Dispose()}
  $extra+='/resource:build\cloudflared.gz,cloudflared.gz'
}
$legal=Get-ChildItem -LiteralPath 'licenses' -File -Filter '*.txt'|Sort-Object Name|ForEach-Object { $_.Name; Get-Content -Raw -LiteralPath $_.FullName -Encoding UTF8 }
$legal | Set-Content -LiteralPath 'build\licenses.txt' -Encoding UTF8
$extra+='/resource:build\licenses.txt,licenses.txt'


& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /out:MailTrace.exe /win32icon:src\mail.ico /resource:src\main.xaml,main.xaml $refs $libs $extra src\app.cs src\relay.cs src\servers.cs
if($LASTEXITCODE -ne 0){throw "compile failed"}
$p=Start-Process -FilePath (Resolve-Path 'MailTrace.exe').Path -WorkingDirectory (Get-Location).Path -WindowStyle Hidden -ArgumentList '--self-test' -Wait -PassThru
Get-Content -LiteralPath 'build\result.txt' -TotalCount 16
if($p.ExitCode -ne 0){throw "test failed"}
