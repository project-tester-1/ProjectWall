# Privacy & Offline Hygiene Scanner
# Scans tracked/source files for accidental local paths, emails, usernames, or forbidden network APIs.

param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = "Stop"

$patterns = @(
    @{ Name = "Windows User Path"; Regex = '(?i)[a-z]:\\users\\[^\\/\s]+' },
    @{ Name = "Email Address";     Regex = '[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}' },
    @{ Name = "Network API (C#)";  Regex = '\b(HttpClient|WebClient|HttpWebRequest|Socket|TcpClient|UdpClient|WebView2)\b' }
)

$includeExt = @('.cs', '.csproj', '.props', '.sln', '.slnx', '.md', '.ps1', '.json', '.xaml', '.txt')
$files = Get-ChildItem -Path $Root -Recurse -File | Where-Object {
    $_.FullName -notmatch '\\(bin|obj|dist|\.git|\.vs|\.worktrees|data|logs)\\' -and
    ($includeExt -contains $_.Extension.ToLowerInvariant() -or $_.Name -in @('.gitignore', 'LICENSE'))
}

$findings = 0
foreach ($file in $files) {
    if ($file.FullName -eq $PSCommandPath) { continue }
    $lines = Get-Content -Path $file.FullName -ErrorAction SilentlyContinue
    for ($i = 0; $i -lt $lines.Count; $i++) {
        foreach ($p in $patterns) {
            if ($lines[$i] -match $p.Regex) {
                # Allow documented policy mentions in docs/ and security-audit.ps1 for Network APIs
                if ($p.Name -eq "Network API (C#)" -and ($file.Extension -eq ".md" -or $file.Name -eq "security-audit.ps1")) { continue }
                # Allow offline-sandboxed WebView2 solely in WebWallpaperHost.cs and ProjectWall.Renderer.csproj
                if ($p.Name -eq "Network API (C#)" -and $lines[$i] -match '\bWebView2\b' -and $lines[$i] -notmatch '\b(HttpClient|WebClient|HttpWebRequest|Socket|TcpClient|UdpClient)\b' -and $file.Name -in @("WebWallpaperHost.cs", "ProjectWall.Renderer.csproj")) { continue }
                Write-Warning "$($p.Name) in $($file.FullName):$($i + 1) -> $($lines[$i].Trim())"
                $findings++
            }
        }
    }
}

if ($findings -gt 0) {
    Write-Error "Privacy/Offline hygiene scan failed with $findings finding(s)."
    exit 1
}

Write-Host "Privacy & offline hygiene scan passed ($($files.Count) files checked, 0 findings)." -ForegroundColor Green
