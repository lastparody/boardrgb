[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

foreach ($taskName in @("BoardRGB", "BoardRGBLite", "GigabyteRGBLite", "GigabyteIT5702RGB")) {
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
        Write-Host "Gorev Zamanlayici gorevi silindi: \$taskName"
    }
}

foreach ($dir in @(
    (Join-Path $env:LOCALAPPDATA "BoardRGB"),
    (Join-Path $env:LOCALAPPDATA "BoardRGBLite"),
    (Join-Path $env:LOCALAPPDATA "GigabyteRGBLite"),
    (Join-Path $env:LOCALAPPDATA "GigabyteIT5702RGB"),
    "C:\Program Files\BoardRGB",
    "C:\ProgramData\BoardRGB",
    "C:\Program Files\BoardRGBLite",
    "C:\ProgramData\BoardRGBLite",
    "C:\Program Files\GigabyteRGBLite",
    "C:\ProgramData\GigabyteRGBLite"
)) {
    if (Test-Path $dir) {
        Remove-Item -Path $dir -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "Klasor silindi: $dir"
    }
}

foreach ($lnk in @(
    (Join-Path ([Environment]::GetFolderPath("Programs")) "BoardRGB.lnk"),
    (Join-Path ([Environment]::GetFolderPath("CommonPrograms")) "BoardRGB.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "BoardRGB Lite.lnk"),
    (Join-Path ([Environment]::GetFolderPath("CommonPrograms")) "BoardRGB Lite.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "Gigabyte RGB Lite.lnk"),
    (Join-Path ([Environment]::GetFolderPath("CommonPrograms")) "Gigabyte RGB Lite.lnk")
)) {
    if (Test-Path $lnk) {
        Remove-Item -Path $lnk -Force -ErrorAction SilentlyContinue
        Write-Host "Kisayol silindi: $lnk"
    }
}

Write-Host "Kaldirma tamamlandi."
