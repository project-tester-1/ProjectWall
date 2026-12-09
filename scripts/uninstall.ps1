# ProjectWall Clean Uninstaller
# Stops ProjectWall processes, removes per-user startup entry, and deletes application-created data.
# External user wallpaper folders are never modified or deleted.

param(
    [switch]$IncludeImportedLibrary
)

$ErrorActionPreference = "Stop"

foreach ($procName in @("ProjectWall.UI", "ProjectWall.Renderer")) {
    Get-Process -Name $procName -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}

$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Test-Path $runKey) {
    Remove-ItemProperty -Path $runKey -Name "ProjectWall" -ErrorAction SilentlyContinue
}

$localData = Join-Path $env:LOCALAPPDATA "ProjectWall"
if (Test-Path $localData) {
    if ($IncludeImportedLibrary) {
        Remove-Item -Path $localData -Recurse -Force
    } else {
        foreach ($sub in @("config", "thumbnails", "fallback", "quarantine", "logs")) {
            $p = Join-Path $localData $sub
            if (Test-Path $p) { Remove-Item -Path $p -Recurse -Force }
        }
        Write-Host "Preserved imported copies in $localData\library. Pass -IncludeImportedLibrary to remove them as well."
    }
}

Write-Host "ProjectWall uninstalled cleanly. Original external user wallpapers were preserved." -ForegroundColor Green
