param(
    [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

# Close running ProjectWall instances before updating dist\latest binaries
Get-Process -Name "ProjectWall*" -ErrorAction SilentlyContinue | ForEach-Object {
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Milliseconds 300

$env:DOTNET_ROOT = Split-Path -Parent $dotnet
& $dotnet build (Join-Path $root "ProjectWall.sln") -c Release -m:1 -p:UseSharedCompilation=false --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$latestDir = Join-Path $root "dist\latest"
New-Item -ItemType Directory -Force -Path $latestDir | Out-Null

$rendererOut = Join-Path $root "src\ProjectWall.Renderer\bin\x64\Release\net10.0-windows\win-x64"
$uiOut = Join-Path $root "src\ProjectWall.UI\bin\x64\Release\net10.0-windows\win-x64"

Copy-Item -Path (Join-Path $rendererOut "*") -Destination $latestDir -Recurse -Force
Copy-Item -Path (Join-Path $uiOut "*") -Destination $latestDir -Recurse -Force

$targetExe = Join-Path $latestDir "ProjectWall.UI.exe"
$wsh = New-Object -ComObject WScript.Shell

function Update-Shortcut($lnkPath, $exePath) {
    $sc = $wsh.CreateShortcut($lnkPath)
    $sc.TargetPath = $exePath
    $sc.WorkingDirectory = Split-Path -Parent $exePath
    $sc.IconLocation = "$exePath,0"
    $sc.Description = "ProjectWall Live Wallpaper Engine"
    $sc.Save()
}

# Keep Start Menu and Desktop shortcuts pointed at dist\latest\ProjectWall.UI.exe
$programsDir = [Environment]::GetFolderPath("Programs")
if ($programsDir -and (Test-Path $programsDir)) {
    Update-Shortcut (Join-Path $programsDir "ProjectWall.lnk") $targetExe
}

$desktopDir = [Environment]::GetFolderPath("DesktopDirectory")
if ($desktopDir -and (Test-Path $desktopDir)) {
    Update-Shortcut (Join-Path $desktopDir "ProjectWall.lnk") $targetExe
}

# Update any existing Taskbar pinned ProjectWall shortcuts to dist\latest\ProjectWall.UI.exe
$taskbarDir = Join-Path $env:APPDATA "Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
$updatedTaskbarPins = 0
if (Test-Path $taskbarDir) {
    Get-ChildItem -Path $taskbarDir -Filter "*ProjectWall*.lnk" -ErrorAction SilentlyContinue | ForEach-Object {
        Update-Shortcut $_.FullName $targetExe
        $updatedTaskbarPins++
    }
}

Write-Host "Synced latest Release build to: $targetExe" -ForegroundColor Green
Write-Host "Desktop & Start Menu shortcuts updated to latest version." -ForegroundColor Green
if ($updatedTaskbarPins -gt 0) {
    Write-Host "Updated $updatedTaskbarPins pinned taskbar shortcut(s) to the latest version." -ForegroundColor Green
} else {
    Write-Host "Start Menu shortcut updated. Pin ProjectWall from the taskbar or Start Menu once so it always launches dist\latest\ProjectWall.UI.exe." -ForegroundColor Yellow
}

if (-not $NoLaunch) {
    Start-Process -FilePath $targetExe
}
