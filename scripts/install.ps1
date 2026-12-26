[CmdletBinding()]
param(
    [ValidateSet("User", "Boot")]
    [string]$Mode = "Boot",
    [string]$Color = "FFFFFF",
    [int]$Brightness = 65,
    [ValidateSet("static", "pulse", "flash", "dflash", "cycle", "wave", "off")]
    [string]$RgbMode = "static",
    [ValidateRange(1, 10)]
    [int]$Speed = 5
)

$ErrorActionPreference = "Stop"

$distExe = Join-Path $PSScriptRoot "..\dist\BoardRGB.exe"
if (-not (Test-Path $distExe)) {
    & (Join-Path $PSScriptRoot "build.ps1")
}

$installFlag = if ($Mode -eq "Boot") { "--install-boot" } else { "--install-user" }
$argsList = @($installFlag, "--color", $Color, "--brightness", $Brightness, "--mode", $RgbMode, "--speed", $Speed, "--log")

if ($Mode -eq "Boot") {
    $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    if ($isAdmin) {
        $p = Start-Process -FilePath $distExe -ArgumentList $argsList -Wait -PassThru
    } else {
        Write-Host "Bilgisayar acilisinda kurulum icin Yonetici izni isteniyor..."
        $p = Start-Process -FilePath $distExe -ArgumentList $argsList -Verb RunAs -Wait -PassThru
    }
    if ($p.ExitCode -ne 0) {
        throw "Kurulum basarisiz veya iptal edildi, exit code: $($p.ExitCode)"
    }
    Write-Host "Kuruldu: C:\Program Files\BoardRGB\BoardRGB.exe"
    $logPath = "C:\ProgramData\BoardRGB\last-run.log"
} else {
    $p = Start-Process -FilePath $distExe -ArgumentList $argsList -Wait -PassThru
    if ($p.ExitCode -ne 0) {
        throw "Kurulum basarisiz, exit code: $($p.ExitCode)"
    }
    Write-Host "Kuruldu: $env:LOCALAPPDATA\BoardRGB\BoardRGB.exe"
    $logPath = "$env:LOCALAPPDATA\BoardRGB\last-run.log"
}

if (Test-Path $logPath) {
    Get-Content $logPath
}
