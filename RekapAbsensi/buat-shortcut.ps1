# Membuat shortcut "Rekap Absensi" di Desktop yang menunjuk ke bin\RekapAbsensi.exe.
# Jalankan lewat "Buat Shortcut Desktop.bat" (klik dua kali), atau langsung skrip ini.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe  = Join-Path $root 'bin\RekapAbsensi.exe'

if (-not (Test-Path $exe)) {
    Write-Host "RekapAbsensi.exe tidak ditemukan di: $exe" -ForegroundColor Red
    Write-Host "Build dulu dengan build.ps1, atau jalankan skrip ini dari dalam folder RekapAbsensi."
    Read-Host "Tekan Enter untuk menutup"
    exit 1
}

$desktop = [Environment]::GetFolderPath('Desktop')
$lnk = Join-Path $desktop 'Rekap Absensi.lnk'

$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut($lnk)
$sc.TargetPath       = $exe
$sc.WorkingDirectory = Split-Path $exe
$sc.IconLocation     = "$exe,0"
$sc.Description       = 'Rekap Absensi Karyawan'
$sc.Save()

Write-Host "Shortcut dibuat di Desktop: $lnk" -ForegroundColor Green
Read-Host "Tekan Enter untuk menutup"
