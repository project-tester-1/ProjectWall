# Security Policy

## Offline-First & Zero-Network Guarantee
ProjectWall is designed to operate **100% offline**:
- No telemetry, analytics, crash reporting, or update checks.
- No embedded browser, online wallpaper gallery, or remote fetching.
- All wallpaper imports and antivirus scans happen strictly locally.

## Untrusted Input & Malware Scanning
- Every imported wallpaper is treated as untrusted input.
- Files undergo path canonicalization, extension allowlisting, magic-byte validation, and local antivirus scanning (Windows Defender / AMSI where available).
- If no local antivirus scanner is available, ProjectWall explicitly warns the user and never claims the file is malware-free.

## Reporting a Vulnerability
Please report security issues privately through the repository's security advisory channel once published, including:
- Component affected (`Core`, `Renderer`, `UI`)
- Reproduction steps and impact assessment
- Windows 11 build and .NET runtime version
