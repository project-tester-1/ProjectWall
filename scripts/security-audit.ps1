# Stage 6 Security & Offline Audit
# Verifies compiled assemblies and dependencies contain zero forbidden network/browser references.

param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = "Stop"

$global:LASTEXITCODE = 0
& (Join-Path $PSScriptRoot "check-privacy.ps1") -Root $Root
if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$forbiddenNetRefs = @("System.Net.Http", "System.Net.Sockets", "System.Net.WebSockets")
$depsFiles = Get-ChildItem -Path (Join-Path $Root "src") -Recurse -Filter "*.deps.json" |
    Where-Object { $_.FullName -match "\\Release\\" }

if ($depsFiles.Count -eq 0) {
    Write-Error "No Release .deps.json manifests found; build Release configuration before running security-audit.ps1."
    exit 1
}

$findings = 0
foreach ($deps in $depsFiles) {
    $content = Get-Content -Path $deps.FullName -Raw
    foreach ($forbidden in $forbiddenNetRefs) {
        if ($content -match [regex]::Escape($forbidden)) {
            Write-Warning "Forbidden network dependency '$forbidden' found in $($deps.FullName)"
            $findings++
        }
    }

    if ($deps.Name -ne "ProjectWall.Renderer.deps.json" -and $content -match [regex]::Escape("Microsoft.Web.WebView2")) {
        Write-Warning "Forbidden browser dependency 'Microsoft.Web.WebView2' found outside ProjectWall.Renderer in $($deps.FullName)"
        $findings++
    }
}

if ($findings -gt 0) {
    Write-Error "Security audit failed with $findings forbidden dependency finding(s)."
    exit 1
}

Write-Host "Stage 6 security & offline audit passed ($($depsFiles.Count) Release dependency manifests checked, 0 findings)." -ForegroundColor Green
