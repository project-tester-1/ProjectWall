param(
    [string]$Version = "0.1.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

$distDir = Join-Path $root "dist"
$stageDir = Join-Path $distDir "ProjectWall-v$Version-win-x64-portable"
$zipPath = Join-Path $distDir "ProjectWall-v$Version-win-x64-portable.zip"

if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

& $dotnet build (Join-Path $root "ProjectWall.sln") -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$rendererOut = Join-Path $root "src\ProjectWall.Renderer\bin\x64\Release\net10.0-windows\win-x64"
$uiOut = Join-Path $root "src\ProjectWall.UI\bin\x64\Release\net10.0-windows\win-x64"

Copy-Item -Path (Join-Path $rendererOut "*") -Destination $stageDir -Recurse -Force
Copy-Item -Path (Join-Path $uiOut "*") -Destination $stageDir -Recurse -Force

# Enable true Portable Mode by default in the portable release package
Set-Content -Path (Join-Path $stageDir "portable.flag") -Value "portable=true" -Encoding ASCII

$license = Join-Path $root "LICENSE"
$readme = Join-Path $root "README.md"
if (Test-Path $license) { Copy-Item $license $stageDir -Force }
if (Test-Path $readme) { Copy-Item $readme $stageDir -Force }

Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath $zipPath -CompressionLevel Optimal
Write-Host "Created portable release package: $zipPath" -ForegroundColor Green
