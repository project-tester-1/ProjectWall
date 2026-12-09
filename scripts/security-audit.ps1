# Stage 6 Security & Offline Audit
# Verifies compiled assemblies and dependencies contain zero network/browser references.

param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = "Stop"

& (Join-Path $PSScriptRoot "check-privacy.ps1") -Root $Root
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$forbiddenRefs = @("System.Net.Http", "System.Net.Sockets", "System.Net.WebSockets", "Microsoft.Web.WebView2")
$depsFiles = Get-ChildItem -Path (Join-Path $Root "src") -Recurse -Filter "*.deps.json" |
    Where-Object { $_.FullName -match "\\Release\\" }

$findings = 0
foreach ($deps in $depsFiles) {
    $content = Get-Content -Path $deps.FullName -Raw
    foreach ($forbidden in $forbiddenRefs) {
        if ($content -match [regex]::Escape($forbidden)) {
            Write-Warning "Forbidden network/browser dependency '$forbidden' found in $($deps.FullName)"
            $findings++
        }
    }
}

if ($findings -gt 0) {
    Write-Error "Security audit failed with $findings forbidden dependency finding(s)."
    exit 1
}

Write-Host "Stage 6 security & offline audit passed ($($depsFiles.Count) Release dependency manifests checked, 0 findings)." -ForegroundColor Green
