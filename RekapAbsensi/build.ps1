# Build RekapAbsensi.exe memakai compiler bawaan .NET Framework 4.x (tidak perlu Visual Studio).
# Harus 32-bit (x86) karena driver Jet 4.0 untuk MDB Access 97 hanya tersedia 32-bit.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc  = Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$out  = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $out | Out-Null

$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$icon = Join-Path $root 'app.ico'
$iconArg = @()
if (Test-Path $icon) { $iconArg = @("/win32icon:$icon") }
& $csc /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 `
    $iconArg `
    /out:"$out\RekapAbsensi.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Data.dll /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll /r:System.Security.dll /r:System.Web.Extensions.dll `
    $sources
if ($LASTEXITCODE -ne 0) { throw "Build gagal" }
Write-Host "OK -> $out\RekapAbsensi.exe"
