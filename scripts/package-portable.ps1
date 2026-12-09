param(
    [string]$Version = "0.1.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
$hasSdks = if ($dotnet) { (& $dotnet --list-sdks 2>$null) } else { $null }
if (-not $hasSdks) {
    $userDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
    if (Test-Path $userDotnet) { $dotnet = $userDotnet }
}

$stageDir = Join-Path $root "artifacts\portable-stage"
$zipPath = Join-Path $root "artifacts\ProjectWall-v$Version-win-x64-portable.zip"

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

& $dotnet publish (Join-Path $root "src\ProjectWall.Renderer\ProjectWall.Renderer.csproj") -c Release -r win-x64 --no-self-contained -o $stageDir --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $dotnet publish (Join-Path $root "src\ProjectWall.UI\ProjectWall.UI.csproj") -c Release -r win-x64 --no-self-contained -o $stageDir --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

New-Item -ItemType File -Path (Join-Path $stageDir "portable.flag") -Force | Out-Null
Copy-Item (Join-Path $root "LICENSE") $stageDir
Copy-Item (Join-Path $root "SECURITY.md") $stageDir
Copy-Item (Join-Path $root "scripts\uninstall.ps1") $stageDir

Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath $zipPath
Write-Host "Portable package created: $zipPath" -ForegroundColor Green
