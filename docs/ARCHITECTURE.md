# ProjectWall — System Architecture

> **Status:** Stage 1 Architecture Specification  
> **Temporary Codename:** `ProjectWall` (final branding TBD)  
> **License:** Apache-2.0  
> **Target Runtime:** Windows 11 (x64), .NET 10 LTS

---

## 1. Core Architectural Principles

1. **100% Offline by Design:** Zero internet access, zero telemetry, zero accounts, zero auto-updaters, zero embedded browser/marketplace.
2. **Split-Process Model (0 MB UI Idle):** The resident background renderer and the Library/Settings UI are completely separate processes. Closing the UI terminates the UI process immediately.
3. **Least Privilege & Clean-Room Native Win32:** Runs under standard user privileges (`asInvoker`). No services, drivers, scheduled tasks, or elevated helpers.
4. **Resource Efficiency First:** Hardware-accelerated D3D11 + Media Foundation playback, event-driven desktop physics, maximized-window culling, and static-frame fallback.

---

## 2. Process & Component Architecture

```
+-------------------------------------------------------------------+
|                        User Session (Standard)                    |
|                                                                   |
|  +---------------------------+      Named Pipe (User-SID ACL)     |
|  |   ProjectWall.UI (WPF)    | <================================> |
|  |  - Library & Import       |   \\.\pipe\ProjectWall.IPC.<SID>   |
|  |  - Settings & Playlists   |                                    |
|  |  - Exits on Close (0 MB)  |      +--------------------------+  |
|  +---------------------------+      |  ProjectWall.Renderer    |  |
|                                     |  - System Tray Icon      |  |
|  +---------------------------+      |  - Progman/WorkerW Host  |  |
|  |   ProjectWall.Core        |      |  - D3D11 + MediaFound.   |  |
|  |  - Config & Storage       |      |  - Window/Icon Physics   |  |
|  |  - Import & AV Scanner    |      |  - Culling & Watchdog    |  |
|  |  - IPC Protocol           |      +--------------------------+  |
|  |  - Media Abstraction      |                 |                  |
|  +---------------------------+                 v                  |
|                                     +--------------------------+  |
|                                     | Windows Desktop (WorkerW)|  |
|                                     | Behind SHELLDLL_DefView  |  |
|                                     +--------------------------+  |
+-------------------------------------------------------------------+
```

### 2.1 Component Responsibilities
- **`ProjectWall.Core`** (Class Library):
  - Configuration & state persistence (JSON, atomic temp-file + replace).
  - Path resolution for **Per-User** (`%LOCALAPPDATA%\ProjectWall\`) and **Portable** (`./data/`) modes.
  - Local wallpaper import pipeline, magic-byte/container validation, and local Windows Defender (`MpCmdRun.exe`) / AMSI integration.
  - `IMediaDecoder` abstraction (Media Foundation implementation first; extensible for future local decoders without touching the renderer).
  - Named-pipe IPC message contracts and `PipeSecurity` ACL builder.
- **`ProjectWall.Renderer`** (WinExe, Resident Tray + Wallpaper Host):
  - Single-instance mutex (`Local\ProjectWall.Renderer.<SID>`).
  - System tray icon (middle-click to pause/resume, context menu to open UI, switch wallpaper, or exit).
  - Win32 `Progman` / `WorkerW` parenting behind desktop icons (`SHELLDLL_DefView`).
  - Direct3D 11 swapchain & frame presenter (per-monitor, clone, or span).
  - **Window & Desktop-Icon-Aware Physics** engine driven by `SetWinEventHook` and display-change messages (`WM_DISPLAYCHANGE`, `WM_DPICHANGED`).
  - **Optimization & Watchdog Engine**:
    - Maximized/fullscreen window culling (0% GPU / <0.2% CPU).
    - Sustained CPU (`80%` for 15s, resume `<65%`) & GPU (`85%` for 15s, resume `<70%`) auto-pause with 30s cooldown.
    - RAM watchdog (`500 MB` default limit: soft warning + resource trim at `400 MB`, controlled fallback to static frame at `500 MB` after 3 sustained checks).
    - Crash-loop guard (2 crashes within 15s → restore static fallback).
    - Zero-flash static fallback via `IDesktopWallpaper` / `SystemParametersInfo(SPI_SETDESKWALLPAPER)`.
- **`ProjectWall.UI`** (WPF App, On-Demand):
  - Matte Charcoal theme (`#131318` background, `#292934` surface, `#8989AA` accent, `#E6E6EB` / `#A2A2AD` text, `#363641` borders, `#333341` hover, `6px` corner radius, `Inter` font).
  - Library grid, drag-and-drop / file picker / folder import, custom folder watcher config, multi-monitor layout, playlists/scheduling, and settings.
  - Terminates completely on window close (`ShutdownMode.OnMainWindowClose`).

---

## 3. Local Data Storage & Strict Network Boundaries

### 3.1 Storage Layout
- **Per-User Mode** (default): `%LOCALAPPDATA%\ProjectWall\`
- **Portable Mode** (triggered by presence of `portable.flag` or `./data/` alongside executable): `./data/`

```
<DataRoot>/
├── config/
│   ├── settings.json
│   └── library.json
├── library/          # Validated, locally stored wallpaper media
├── thumbnails/       # Generated local preview thumbnails
├── fallback/         # Static fallback frames for zero-flash recovery
├── staging/          # Isolated TOCTOU-free import staging
├── quarantine/       # Suspicious/blocked imports (non-executable .quarantine)
└── logs/             # Local rotating diagnostic & security scan logs
```

### 3.2 Network Boundary
- **Zero Network APIs:** No `HttpClient`, `WebClient`, `Sockets`, `WinINet`, `WinHTTP`, or `WebView2` in the core binaries.
- Users download wallpapers externally via their own browser and import locally.
- Updates are downloaded externally by the user and installed manually.

---

## 4. Win32 Integration & Security Implications

1. **Desktop Parenting (`Progman` / `WorkerW`):**
   - Send `0x052C` (`WM_SPAWN_WORKER`) via `SendMessageTimeout` to `Progman`, locate the `WorkerW` sibling behind `SHELLDLL_DefView`, and host a borderless `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` child window.
   - Fallback detection for Windows 11 24H2+ `WorkerW` hierarchy variations (verify parent/sibling Z-order without assuming a single fixed layout).
2. **Desktop Icon & Window Bounds (Signature Feature):**
   - **Window bounds:** `EnumWindows` + `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)` + `GetWindowLong` visibility/cloaked (`DWMWA_CLOAKED`) checks.
   - **Desktop icon bounds:** Read-only `LVM_GETITEMCOUNT` / `LVM_GETITEMRECT` targeting `SysListView32` under `SHELLDLL_DefView` using cross-process `VirtualAllocEx` / `ReadProcessMemory` on the same-user `explorer.exe` process (never DLL injection).
   - **Event-driven updates:** Use `SetWinEventHook` (`EVENT_OBJECT_LOCATIONCHANGE`, `EVENT_SYSTEM_FOREGROUND`, `EVENT_SYSTEM_MOVESIZEEND`) and `WM_DISPLAYCHANGE` so no tight polling loop is needed.
   - **DPI & Multi-Monitor:** Normalize all window/icon rectangles using `MonitorFromWindow` and `GetDpiForMonitor` into virtual/per-monitor render coordinates.

---

## 5. Measurable Resource Targets

| Scenario | CPU Target | GPU Target | RAM Target |
|---|---|---|---|
| UI Closed (Idle) | `0%` (UI) | `0%` (UI) | `0 MB` (UI) |
| Static Wallpaper Idle | `< 0.5%` | `0%` | `< 45 MB` |
| Maximized/Fullscreen Culled | `< 0.2%` | `0%` | `< 50 MB` |
| 1080p 30 FPS Video (HW Decode) | `< 3.0%` | `< 8.0%` | `< 120 MB` |
| Watchdog Soft Warning / Hard Cap | — | — | `400 MB` / `500 MB` |

---

## 6. Dependencies & Licensing

| Component | Purpose | License | Compatibility |
|---|---|---|---|
| .NET 10 LTS | Runtime & WPF | MIT | Compatible with Apache-2.0 |
| `Vortice.Windows` (Direct3D11 / DXGI / MediaFoundation) | Thin managed Win32/COM bindings | MIT | Compatible with Apache-2.0 |
| `xUnit` | Unit & integration tests | Apache-2.0 | Same license |

No GPL, proprietary, telemetry, or network-dependent NuGet packages are permitted.

---

## 7. Installation, Updating & Complete Uninstallation

- **Installation:** Per-user installer (no UAC/admin) or Portable `.zip`.
- **Registry Footprint (Per-User Mode only):** At most one value when "Start with Windows" is enabled: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ProjectWall`. Portable mode writes zero registry keys.
- **Uninstallation:**
  1. Gracefully signal and terminate `ProjectWall.Renderer` and `ProjectWall.UI`.
  2. Remove `HKCU\...\Run\ProjectWall` and Start Menu/Desktop shortcuts created by the installer.
  3. Delete application binaries and `<DataRoot>` (caches, thumbnails, logs, settings, fallback frames), while **preserving** any external user wallpaper folders.
  4. Clearly inform the user before deleting locally imported copies inside `<DataRoot>\library\`.

---

## 8. Technical Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Windows 11 `WorkerW` hierarchy changes across builds | Wallpaper renders above icons or fails to attach | Feature-detect `SHELLDLL_DefView` parent/sibling order; fall back cleanly to static `IDesktopWallpaper`. |
| `SysListView32` cross-process read blocked or race on Explorer restart | Icon physics stops working | Re-acquire `SHELLDLL_DefView` handle on `TaskbarCreated` message; fail gracefully to window-only physics. |
| Malformed video/image crashes Media Foundation decoder | Renderer crash loop | Validate headers pre-decode; run watchdog crash-loop counter (2 crashes in 15s → static fallback). |
| Mixed-DPI multi-monitor coordinate mismatch | Physics boxes misaligned | Query `GetDpiForMonitor` per display and transform physical screen coords to each swapchain's local space. |
