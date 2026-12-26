# BoardRGB - Kaynak koddan derleyip baslatir
# Kullanim: irm https://raw.githubusercontent.com/lastparody/boardrgb/main/run.ps1 | iex

$ErrorActionPreference = "Stop"

$repoRaw = "https://raw.githubusercontent.com/lastparody/boardrgb/main/src"
$files = @(
    "AssemblyInfo.cs",
    "HidNative.cs",
    "RgbModels.cs",
    "VendorControllers.cs",
    "RgbController.cs",
    "AppConfigAndTasks.cs",
    "MainForm.cs",
    "Program.cs"
)

$csc = @(
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $csc) {
    throw "Windows .NET Framework C# compiler (csc.exe) not found."
}

$localRoot = if ($PSScriptRoot) { $PSScriptRoot } else { $null }
if ($localRoot -and (Test-Path (Join-Path $localRoot "src\Program.cs"))) {
    $srcDir = Join-Path $localRoot "src"
    $srcPaths = $files | ForEach-Object { Join-Path $srcDir $_ }
    $manifestPath = Join-Path $srcDir "app.manifest"
    $outDir = Join-Path $localRoot "dist"
} else {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 -bor 3072
    $workDir = Join-Path $env:TEMP "BoardRGB-Run"
    $srcDir = Join-Path $workDir "src"
    New-Item -ItemType Directory -Force -Path $srcDir | Out-Null

    Write-Host "Preparing BoardRGB..." -ForegroundColor Cyan
    $wc = New-Object System.Net.WebClient
    $wc.Encoding = [System.Text.Encoding]::UTF8
    try {
        $srcPaths = @()
        foreach ($f in $files) {
            $dst = Join-Path $srcDir $f
            $wc.DownloadFile("$repoRaw/$f", $dst)
            $srcPaths += $dst
        }
        $manifestPath = Join-Path $srcDir "app.manifest"
        try { $wc.DownloadFile("$repoRaw/app.manifest", $manifestPath) } catch { $manifestPath = $null }
    } finally {
        $wc.Dispose()
    }
    $outDir = $workDir
}

New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outExe = Join-Path $outDir "BoardRGB.exe"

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
if ($manifestPath -and (Test-Path $manifestPath)) {
    $cscArgs += "/win32manifest:$manifestPath"
}
$cscArgs += $srcPaths

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Build failed (exit code: $LASTEXITCODE)"
}

if ($args.Count -gt 0) {
    Start-Process -FilePath $outExe -ArgumentList $args
} else {
    Start-Process -FilePath $outExe
}
