[CmdletBinding()]
param(
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $PSScriptRoot "..\dist"
}

$cscPaths = @(
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)

$csc = $cscPaths | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
    throw "Windows .NET Framework C# compiler (csc.exe) bulunamadi."
}

$srcDir = Resolve-Path (Join-Path $PSScriptRoot "..\src")
$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
$manifest = Join-Path $srcDir "app.manifest"

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$resolvedOut = Resolve-Path $OutDir
$outExe = Join-Path $resolvedOut "BoardRGB.exe"

Write-Host "Derleniyor: $outExe"
$cscArgs = @(
    "/nologo",
    "/codepage:65001",
    "/target:winexe",
    "/platform:anycpu",
    "/subsystemversion:6.00",
    "/optimize+",
    "/r:System.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/out:$outExe"
)
if (Test-Path $manifest) {
    $cscArgs += "/win32manifest:$manifest"
}
$cscArgs += $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Derleme basarisiz, exit code: $LASTEXITCODE"
}

Copy-Item -Path (Join-Path $PSScriptRoot "..\config.ini") -Destination (Join-Path $resolvedOut "config.ini") -Force

$sizeKb = [math]::Round((Get-Item $outExe).Length / 1KB, 1)
Write-Host "Basarili! Boyut: $sizeKb KB -> $outExe"
