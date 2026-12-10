# ProjectWall

An **offline-first, zero-telemetry, lightweight Windows 11 live & interactive wallpaper engine** built on `.NET 10 LTS`, `Direct3D 11`, `Media Foundation`, and a separate Neo-Brutalist WPF studio UI (`0 MB` UI RAM when closed).

---

## Key Features
- **100% Offline & Zero Telemetry:** No internet access, no accounts, no update checks, no embedded browser.
- **Split-Process Architecture:** `ProjectWall.Renderer` stays in the system tray; `ProjectWall.UI` exits completely when closed (`0 MB` UI idle).
- **Hardware Video & Static Playback:** Direct3D 11 (`VideoProcessorBlt` GPU scaling for `Fill` / `Fit` / `Stretch` / `Center`) + Windows Media Foundation with 30 FPS default cap, per-monitor static wallpapers (`IDesktopWallpaper`), desktop icon show/hide toggle, and zero-flash fallback.
- **Window & Desktop-Icon-Aware Physics (Opt-In):** Ambient particles interact with real desktop icon bounds (`SysListView32`) and open window frames (`DwmGetWindowAttribute`) via event hooks (`SetWinEventHook`), without tight polling.
- **Optimization & Auto-Stop Watchdog:**
  - Maximized-window and fullscreen culling (`0%` GPU / `<0.2%` CPU).
  - Lock-screen (`Win + L`) and Battery Saver auto-pause.
  - Sustained CPU (`80%` / `15s`) & GPU (`85%` / `15s`) auto-pause with `30s` cooldown.
  - `500 MB` RAM watchdog + crash-loop protection (2 unclean starts in `15s` → Safe Static Fallback).
- **Local Malware-Scanning Import Gate:** TOCTOU-free staging, parent/leaf reparse-point checks, dangerous extension blocklist, magic-byte validation, and fail-closed Windows Defender (`MpCmdRun.exe`) scanning + quarantine.
- **Custom Folder Watching, Playlists & Portable Mode:** `FileSystemWatcher` auto-import, `PrimaryOnly` / `Clone` / `Span` multi-monitor layouts, and `portable.flag` zero-registry mode.

---

## Build & Run
Requirements: Windows 11 (x64) and [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet test ProjectWall.sln
dotnet build ProjectWall.sln -c Release
```

Launch the Library & Settings UI:
```powershell
dotnet run -c Release --project src\ProjectWall.UI\ProjectWall.UI.csproj
```

Create a Portable `.zip` package:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\package-portable.ps1
```

## Security & Privacy
See [SECURITY.md](SECURITY.md) and [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md).
Run the automated hygiene and offline audit:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\security-audit.ps1
```

## License
Licensed under the [Apache-2.0 License](LICENSE).
