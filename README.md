# ProjectWall

An **offline-first, zero-telemetry, lightweight Windows 11 live, shader, and interactive wallpaper engine** built on `.NET 10 LTS`, `Direct3D 11`, `Media Foundation`, an offline-sandboxed `WebView2` host, and a split-process WPF Studio UI (`0 MB` UI RAM when closed).

---

## Key Features
- **100% Offline & Zero Telemetry:** No internet access, no accounts, no analytics, and no update checks. Interactive web wallpapers run inside an isolated local virtual-host sandbox (`https://bundle-<n>.projectwall.local/`) with external network requests blocked.
- **Split-Process Architecture:** `ProjectWall.Renderer` stays in the system tray behind `SHELLDLL_DefView`; `ProjectWall.UI` communicates via a User-SID-restricted Named Pipe and exits completely when closed (`0 MB` UI idle).
- **Multi-Engine Wallpaper Playback:**
  - **Static & Animated Images:** Native Windows `IDesktopWallpaper` for zero-RAM static displays, plus animated image playback.
  - **Hardware Video Playback:** Direct3D 11 (`VideoProcessorBlt` GPU scaling for `Fill` / `Fit` / `Stretch` / `Center` / `Span` with pan offset) + Windows Media Foundation with configurable FPS cap and Turbo mode.
  - **Interactive HLSL Shaders:** Real-time GPU shaders (*Starweaver Pulse*, *Chromatic Tide*, *Toward the Horizon*, *Samurai Horizon Clock*, *Blue Lightning Dragon*) with live Speed, Intensity, Accent Color, Style, Difficulty, and Cursor-Reactive controls.
  - **Dynamic Scenes:** Add camera parallax, organic motion, atmospheric mist/light rays, bloom, rain/glass trails, and water ripples to static images.
  - **28 Built-In Interactive Web Presets & Custom Web Bundles:** Self-contained HTML5 / Canvas 2D / WebGL2 / WebAudio wallpapers (such as *PROJECT WALL*, *RX-2100 Propulsion Reactor*, *Tranquil Koi Garden*, *Studio Concert Grand*, *Elemental Sand Forge*, *Rubik's Cube 3D*, *Celestial Star Atlas*, *Obsidian Kinetic*, *Cozy Cat Room*, *Fetch Pup Meadow*, *Hamster Wheel*, and retro/arcade experiences) plus local web-bundle import.
- **Multi-Monitor & Library Organization:**
  - `PrimaryOnly`, `Clone` (shared decoder), `Span`, and `PerDisplay` mixed-wallpaper modes with per-monitor fit/pan positioning and slideshows.
  - Favorites, smart tags, custom collections, desktop icon show/hide toggle, and `FileSystemWatcher` watched-folder auto-import.
- **Window & Desktop-Icon-Aware Physics (Opt-In):** Ambient particles interact with real desktop icon bounds (`SysListView32`) and open window frames (`DwmGetWindowAttribute`) via `SetWinEventHook` without tight polling.
- **Optimization & Auto-Stop Watchdog:**
  - Maximized-window and fullscreen occlusion culling (`0%` GPU / `<0.2%` CPU).
  - Lock-screen (`Win + L`) and Battery Saver / on-battery auto-pause with automatic AC resume.
  - Sustained CPU (`80%` / `15s`) & GPU (`85%` / `15s`) auto-pause with `30s` cooldown.
  - `500 MB` RAM watchdog + crash-loop protection (2 unclean starts in `15s` → Safe Static Fallback restoring the saved/original Windows wallpaper).
- **Local Malware-Scanning Import Gate & Portable Mode:** TOCTOU-free staging, parent/leaf reparse-point checks, dangerous extension blocklist, magic-byte validation, fail-closed Windows Defender (`MpCmdRun.exe`) scanning with quarantine and validation history, plus `portable.flag` zero-registry mode.

---

## Build & Run
Requirements: Windows 11 (x64) and [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet test ProjectWall.sln -c Release
dotnet build ProjectWall.sln -c Release
```

Launch the Library & Settings UI:
```powershell
dotnet run -c Release --project src\ProjectWall.UI\ProjectWall.UI.csproj
```

Build & sync the latest Release binaries to `dist\latest`:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\update-latest.ps1
```

Create a Portable `.zip` package:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\package-portable.ps1
```

## Security & Privacy
See [SECURITY.md](SECURITY.md) and [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md).
Run the automated privacy and offline security audits:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\check-privacy.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\security-audit.ps1
```

## License
Licensed under the [Apache-2.0 License](LICENSE).
