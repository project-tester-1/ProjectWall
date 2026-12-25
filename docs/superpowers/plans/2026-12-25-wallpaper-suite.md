# ProjectWall Wallpaper Suite Overhaul & Clean-Room Pack Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver a single unified clean-room wallpaper pack in `G:\1\ProjectWall_Wallpaper_Pack\` containing 14 standalone offline HTML5 wallpapers (7 improved/replaced existing + 7 new clean-room replicas), synchronize them as built-in presets in `ProjectWall`, rebuild `liquid_aurora` and anchor `constellation_pulse` in D3D11, add `Easy`/`Normal`/`Hard` difficulty modes across all games, remove the 4 unwanted/copyrighted wallpapers, and pass all tests, Release build, browser smoke checks, and `scripts/security-audit.ps1`.

**Architecture:** `ProjectWall.Core` owns `GameDifficulty`, `InteractivePresets`, `BuiltInWebPresets`, `AppSettings`, and `IpcProtocol` validation plus the 14 `WebPresets/<folderKey>/` content bundles mirrored identically in `G:\1\ProjectWall_Wallpaper_Pack\<folderKey>/`. `ProjectWall.Renderer` drives D3D11 shaders (`ShaderEffectPresenter`, `RetroArcadeState`) with mouse-only desktop input forwarding (`DesktopWebInputForwarder`) and startup fallback, while `ProjectWall.UI` renders `InteractiveControlsPanel` difficulty controls and bundled `preview.png` thumbnails.

**Tech Stack:** C# / .NET 10 (`win-x64`), WPF, WinForms + Vortice.Direct3D11 / HLSL (`ps_5_0`), Microsoft.Web.WebView2 (`1.0.4402.50`), HTML5 Canvas / SVG / CSS / WebAudio (100% offline), xUnit, PowerShell.

**Spec:** [2026-12-25-wallpaper-suite-design.md](file:///G:/ProjectWall/docs/superpowers/specs/2026-12-25-wallpaper-suite-design.md)

## Global Constraints

- **100% Offline & Zero External Assets:** Zero `http://`, `https://`, CDN scripts/fonts, `fetch`, `XMLHttpRequest`, or WebSocket calls inside any HTML5 wallpaper or C# core/UI code (`WebView2` permitted solely in `WebWallpaperHost.cs`, `ProjectWall.Renderer.csproj`, and `ProjectWall.Renderer.deps.json`).
- **100% Clean-Room & Zero Copyright Infringement:** Zero third-party sprites, audio recordings, MP4s, brand names (`Capcom`, `Resident Evil`, `Corki`, `Vel'Koz`, `Riot`, `Silk/weavesilk`), or copied source code; all visuals and sound are original procedural Canvas/SVG/WebAudio.
- **Privacy Hygiene:** Zero `Users` home paths, emails, usernames, or machine identifiers anywhere in tracked files (`scripts/check-privacy.ps1` must report 0 findings).
- **Mouse-Complete Desktop Input:** `DesktopWebInputForwarder` remains mouse + scroll-wheel only (`WH_MOUSE_LL`); every HTML5 wallpaper must operate 100% via mouse/scroll/HUD controls on the desktop while keeping keyboard shortcuts active when focused in a window.
- **Single Pack Directory:** `G:\1\ProjectWall_Wallpaper_Pack\` is the sole new top-level folder created under `G:\1\`, holding all 14 clean-room subfolders (`index.html`, `project.json`, `preview.png`).

## Review Focus

1. **Legacy `settings.json` / Invalid `GameDifficulty` IPC:** Deserializing older `settings.json` lacking `InteractiveDifficulty` defaults cleanly to `GameDifficulty.Normal`, and `IpcProtocol.TryValidateRequest` rejects out-of-range `GameDifficulty` values (`(GameDifficulty)99`) — covered by Task 1 tests.
2. **Removed Preset IDs & Stale `ActiveWebWallpaperId` on Startup:** Resolving removed IDs (`quantum_vortex`, `preset_orbital_garden`, `preset_synth_pad`) returns `null`, and `TrayApplicationContext` falls back to static wallpaper on startup if a saved `ActiveWebWallpaperId` is missing — covered by Tasks 1 & 2.
3. **HLSL Compilation & `RetroArcadeState` Difficulty Bounds:** All 6 remaining D3D11 shaders compile cleanly (`ps_5_0`), and `RetroArcadeState.Step` stays finite and in-bounds across `Easy`/`Normal`/`Hard` and large `dt` — covered by Task 2 tests.
4. **Offline Compliance & Importer Compatibility Across All 14 Pack Folders:** Every folder in `G:\1\ProjectWall_Wallpaper_Pack\` passes `WebWallpaperImporter.ImportFolder` and contains zero external URLs or `Users` paths — covered by Task 8 tests.
5. **WebAudio Autoplay Guards & Zero-Size Resize Resilience in HTML5 Bundles:** Every HTML5 wallpaper wraps `AudioContext` in `try/catch`, unlocks cleanly on gesture, guards `Math.max(1, innerWidth/innerHeight)`, and throws zero console/page errors in headless Playwright checks — covered by Tasks 4–8.

---

### Task 1: Core Models, Difficulty Enum, IPC Validation, & Preset Catalog (`ProjectWall.Core`)

**Files:**
- Modify: `G:\ProjectWall\src\ProjectWall.Core\Media\WallpaperTypes.cs:1-105`
- Modify: `G:\ProjectWall\src\ProjectWall.Core\Storage\AppSettings.cs:35-65`
- Modify: `G:\ProjectWall\src\ProjectWall.Core\Ipc\IpcProtocol.cs:140-185`
- Modify: `G:\ProjectWall\src\ProjectWall.Core\Media\BuiltInWebPresets.cs:1-51`
- Test: `G:\ProjectWall\tests\ProjectWall.Tests\InteractiveAndAnimatedTests.cs`
- Test: `G:\ProjectWall\tests\ProjectWall.Tests\WebWallpaperTests.cs`

**Interfaces:**
- Produces: `ProjectWall.Core.Media.GameDifficulty` (`Easy = 0, Normal = 1, Hard = 2`)
- Produces: `EffectParamsUpdate(double? Speed = null, double? Intensity = null, string? AccentHex = null, bool? CursorReactive = null, GameDifficulty? Difficulty = null)`
- Produces: `AppSettings.InteractiveDifficulty` (default `GameDifficulty.Normal`)
- Produces: `BuiltInWebPresets.All` (14 entries: `preset_cyber_deck`, `preset_fluid_ink`, `preset_zen_pond`, `preset_grand_piano`, `preset_gravity_sand`, `preset_origami_mesh`, `preset_arcade_pinball`, `preset_reactor_core`, `preset_holi_burst`, `preset_winged_dragon`, `preset_reptile_cursor`, `preset_silk_studio`, `preset_swarm_bugs`, `preset_void_invaders`)
- Produces: `InteractivePresets.All` (6 entries; `quantum_vortex` removed)

- [ ] **Step 1: Write failing tests for `GameDifficulty`, IPC validation, and updated preset lists**

Add assertions to `InteractiveAndAnimatedTests.cs` and `WebWallpaperTests.cs`:
- `ValidatesApplyInteractivePresetAndUpdateEffectParamsIpc`: assert `EffectParamsUpdate(..., Difficulty: GameDifficulty.Hard)` passes, invalid `(GameDifficulty)99` fails, and `ApplyInteractivePreset` for `"-1|quantum_vortex"` fails.
- `AppSettingsRoundTripsInteractiveProperties`: assert `InteractiveDifficulty = GameDifficulty.Hard` round-trips, and missing property defaults to `GameDifficulty.Normal`.
- `BuiltInWebPresetsAndNewInteractiveShadersResolve`: assert `BuiltInWebPresets.All.Count == 14`, `BuiltInWebPresets.ResolveEntry("preset_orbital_garden") is null`, `BuiltInWebPresets.ResolveEntry("preset_synth_pad") is null`, `InteractivePresets.FindById("quantum_vortex") is null`, and `InteractivePresets.All.Count == 6`.

- [ ] **Step 2: Run targeted unit tests to verify they fail**

Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe test G:\ProjectWall\ProjectWall.sln --filter "FullyQualifiedName~InteractiveAndAnimatedTests|FullyQualifiedName~WebWallpaperTests"`
Expected: FAIL (compile error / missing `GameDifficulty` and old preset counts).

- [ ] **Step 3: Implement `GameDifficulty`, `AppSettings.InteractiveDifficulty`, `IpcProtocol` validation, and preset catalog updates**

- In `WallpaperTypes.cs`: add `GameDifficulty`, extend `EffectParamsUpdate` with `GameDifficulty? Difficulty = null`, and remove the `quantum_vortex` entry from `InteractivePresets.All`.
- In `AppSettings.cs`: add `public GameDifficulty InteractiveDifficulty { get; set; } = GameDifficulty.Normal;`.
- In `IpcProtocol.cs`: in `IpcCommandType.UpdateEffectParams`, validate `if (effectUpdate.Difficulty.HasValue && !Enum.IsDefined(effectUpdate.Difficulty.Value))` returning false with `"Interactive difficulty is invalid."`.
- In `BuiltInWebPresets.cs`: replace `preset_synth_pad` with `preset_grand_piano` (`"Acoustic Grand Piano"`, `"grand_piano"`), remove `preset_orbital_garden`, and append the 7 new presets (`reactor_core`, `holi_burst`, `winged_dragon`, `reptile_cursor`, `silk_studio`, `swarm_bugs`, `void_invaders`).

- [ ] **Step 4: Run `ProjectWall.Core` tests (note `WebPresets` files will resolve once Tasks 4–7 populate them; test preset count/removal & IPC right now)**

Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe test G:\ProjectWall\ProjectWall.sln --filter "FullyQualifiedName~InteractiveAndAnimatedTests"`
Expected: PASS.

- [ ] **Step 5: Commit Core model and IPC updates**

```bash
git -C G:\ProjectWall add src/ProjectWall.Core/Media/WallpaperTypes.cs src/ProjectWall.Core/Storage/AppSettings.cs src/ProjectWall.Core/Ipc/IpcProtocol.cs src/ProjectWall.Core/Media/BuiltInWebPresets.cs tests/ProjectWall.Tests/InteractiveAndAnimatedTests.cs
git -C G:\ProjectWall commit -m "feat(core): add GameDifficulty protocol, update built-in preset catalog, and remove deprecated presets"
```

---

### Task 2: D3D11 Shaders (`constellation_pulse`, `liquid_aurora`, `retro_arcade`, `infinity_runner`), `RetroArcadeState`, & Renderer Sync (`ProjectWall.Renderer`)

**Files:**
- Modify: `G:\ProjectWall\src\ProjectWall.Renderer\Rendering\RetroArcadeState.cs:1-115`
- Modify: `G:\ProjectWall\src\ProjectWall.Renderer\Rendering\ShaderEffectPresenter.cs:84-795`
- Modify: `G:\ProjectWall\src\ProjectWall.Renderer\Tray\TrayApplicationContext.cs:190-210,360-380,1240-1275`
- Test: `G:\ProjectWall\tests\ProjectWall.Tests\InteractiveAndAnimatedTests.cs`
- Test: `G:\ProjectWall\tests\ProjectWall.Tests\WebWallpaperTests.cs`

**Interfaces:**
- Consumes: `GameDifficulty`, `EffectParamsUpdate.Difficulty`, `AppSettings.InteractiveDifficulty`
- Produces: `RetroArcadeState.Step(float dt, float cursorX, float clickAge, float speed, bool cursorReactive, GameDifficulty difficulty = GameDifficulty.Normal, out Vector4? enemyShotInfo)` (or `EnemyShot` property `Vector2` exposed cleanly so signature remains backwards-compatible if 5-arg overload is kept)
- Produces: `ShaderEffectPresenter` pixel shaders for `constellation_pulse`, rebuilt `liquid_aurora`, `cyber_horizon`, `minimal_clock_grid`, `infinity_runner`, `retro_arcade`, `white_dragon` (6–7 entries; `quantum_vortex` deleted)

- [ ] **Step 1: Write failing tests for `RetroArcadeState` difficulty balancing and shader compilation**

In `WebWallpaperTests.cs` / `InteractiveAndAnimatedTests.cs`:
- Assert `RetroArcadeState.Step` across `GameDifficulty.Easy`, `Normal`, `Hard` produces finite `Vector4` coordinates, keeps `_playerX` inside `[0.08f, 0.92f]`, handles `dt = 0.25f` safely, and fires faster / spawns enemy threat state on `Hard` vs `Easy`.
- Assert `ShaderEffectPresenter` compiles every shader in `InteractivePresets.All` (`constellation_pulse`, `liquid_aurora`, `cyber_horizon`, `minimal_clock_grid`, `infinity_runner`, `retro_arcade`, `white_dragon`) cleanly on a headless D3D11 device (or via `Compiler.Compile` when GPU adapter is available, skipping gracefully only if no hardware/WARP device exists—actually WARP or `Vortice.D3DCompiler.Compiler.Compile` compiles HLSL without needing a swapchain!). Let's verify HLSL compilation directly using `Compiler.Compile` in a test!

- [ ] **Step 2: Run tests to verify failure**

Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe test G:\ProjectWall\ProjectWall.sln --filter "FullyQualifiedName~RetroArcade|FullyQualifiedName~Shader"`
Expected: FAIL.

- [ ] **Step 3: Implement `RetroArcadeState` difficulty modes, D3D11 shader rebuilds/updates, and `TrayApplicationContext` wiring**

- **`RetroArcadeState.cs`:** Add `GameDifficulty` parameter (`Easy`: `0.72x` sway, `0.38s` fire cooldown, `0.032f` hit radius, no enemy bolts; `Normal`: `1.0x`, `0.62s`, `0.026f`, occasional enemy bolt; `Hard`: `1.35x`, `0.78s` cooldown, `0.021f` hit radius, frequent aimed enemy bolts). Expose `EnemyBulletPacked` (`-1f` when inactive, else `floor(ex*1000) + ey`) and `ShieldFlash` for `ExtraParams.z/w`.
- **`ShaderEffectPresenter.cs`:**
  - Remove `["quantum_vortex"]`.
  - **`constellation_pulse`:** Set parallax shift to zero (`uv` and `cursor` used directly without subtracting `par`); enhance magnetic node pull near cursor, glowing cursor-to-star threads (`smoothstep`), hero 4-point diffraction flares, and expanding click shockwave ring illuminating stars along the wavefront.
  - **`liquid_aurora`:** Delete existing `liquid_aurora` HLSL completely and author a fresh volumetric shader: deep Arctic starry gradient sky, 20-step smooth curved FBM aurora ribbons (emerald base `#22ff99` -> cyan mid -> violet upper fringe), crisp alpine/pine horizon silhouette at `uv.y = 0.68`, shimmering lake reflection below, and smooth cursor ribbon bend + click shimmer pulse.
  - **`retro_arcade`:** Read difficulty `int diff = (int)ExtraParams.y;` and render 3-letter badge (`EZY`/`NRM`/`HRD`) beside `LVL` plus enemy laser bolts (`ExtraParams.z`) and subtle shield flash (`ExtraParams.w`).
  - **`infinity_runner`:** Read `int diff = (int)ExtraParams.y;` to scale track half-width (`1.95`/`1.65`/`1.38`), scroll velocity (`0.75`/`1.0`/`1.38`), and single vs multi-lane obstacle blocks.
- **`TrayApplicationContext.cs`:**
  - Handle `update.Difficulty` in `IpcCommandType.UpdateEffectParams`.
  - In `OnFrameTick`: pass `_settings.InteractiveDifficulty` to `_retroArcade.Step(...)` and populate `ExtraParams = new Vector4(_retroArcade.Level, (float)_settings.InteractiveDifficulty, _retroArcade.EnemyBulletPacked, _retroArcade.ShieldFlash)`; for all other shaders (including `infinity_runner`), pass `ExtraParams = new Vector4(0f, (float)_settings.InteractiveDifficulty, 0f, 0f)`.
  - On startup (`ActiveWallpaperKind == WallpaperKind.Web`): if `ApplyWebWallpaper(...)` returns a non-null error, clear `ActiveWebWallpaperId = null`, fall back to `Static` (`startWallpaper` if file exists, else `current.png`), and save settings cleanly.

- [ ] **Step 4: Run tests to verify `RetroArcadeState` and all HLSL shaders compile and pass**

Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe test G:\ProjectWall\ProjectWall.sln --filter "FullyQualifiedName~InteractiveAndAnimatedTests"`
Expected: PASS.

- [ ] **Step 5: Commit D3D11 shader and Renderer changes**

```bash
git -C G:\ProjectWall add src/ProjectWall.Renderer/Rendering/RetroArcadeState.cs src/ProjectWall.Renderer/Rendering/ShaderEffectPresenter.cs src/ProjectWall.Renderer/Tray/TrayApplicationContext.cs tests/ProjectWall.Tests/InteractiveAndAnimatedTests.cs
git -C G:\ProjectWall commit -m "feat(renderer): rebuild liquid_aurora, anchor constellation_pulse, add game difficulties, remove quantum_vortex"
```

---

### Task 3: WPF UI Difficulty Selector, Thumbnail Generator, & Security Audit Fix (`ProjectWall.UI` & `scripts/`)

**Files:**
- Modify: `G:\ProjectWall\src\ProjectWall.UI\MainWindow.xaml:481-505`
- Modify: `G:\ProjectWall\src\ProjectWall.UI\MainWindow.xaml.cs:960-1015`
- Modify: `G:\ProjectWall\src\ProjectWall.UI\InteractivePreviewGenerator.cs:1-393`
- Modify: `G:\ProjectWall\scripts\security-audit.ps1:1-33`

**Interfaces:**
- Consumes: `GameDifficulty`, `EffectParamsUpdate`, `AppSettings.InteractiveDifficulty`, `BuiltInWebPresets.All`
- Produces: `DifficultyCombo` inside `InteractiveControlsPanel` (visible for `retro_arcade` & `infinity_runner`), `InteractivePreviewGenerator.EnsurePreviewPng` using `_v2.png` cache + bundled `preview.png` resolution

- [ ] **Step 1: Add `DifficultyCombo` to `MainWindow.xaml` and wire in `MainWindow.xaml.cs`**

- In `MainWindow.xaml` inside `InteractiveControlsPanel`: add a `StackPanel x:Name="InteractiveDifficultyPanel"` with label `"DIFFICULTY"` and `ComboBox x:Name="InteractiveDifficultyCombo"` (`Easy`, `Normal`, `Hard`, `SelectionChanged="OnInteractiveDifficultyChanged"`).
- In `MainWindow.xaml.cs`: populate `InteractiveDifficultyCombo.ItemsSource = Enum.GetValues<GameDifficulty>();`, toggle `InteractiveDifficultyPanel.Visibility` when `card.Id is "retro_arcade" or "infinity_runner"`, load `_settings.InteractiveDifficulty`, and include it in `SendInteractiveParamsUpdateAsync()` (`EffectParamsUpdate(..., difficulty)`). Also update `InteractivePreviewGenerator` filename reference to `interactive_{p.Id}_v2.png` (around lines 765 & 881).

- [ ] **Step 2: Update `InteractivePreviewGenerator.cs`**

- Use `interactive_{presetId}_v2.png` so old cached thumbnails from `0190f5e` are cleanly superseded.
- If `presetId` starts with `preset_`, check `BuiltInWebPresets.ResolveEntry(presetId)` and look for `preview.png` in `entry.RootDir`; if present and valid image bytes, copy/load into `thumbnailsDir` directly so every web preset displays its authentic high-craft preview! Keep fallback procedural painters for all 6 D3D11 presets (removing `quantum_vortex`, updating `DrawConstellation` without shift & `DrawLiquidAurora` to match the new emerald/teal/violet aurora over mountain lake) and fallback painters for `preset_grand_piano` + the 7 new presets (removing `preset_orbital_garden` & `preset_synth_pad`).

- [ ] **Step 3: Fix `scripts/security-audit.ps1`**

- Replace `if ($LASTEXITCODE -ne 0)` bug after `& check-privacy.ps1` with explicit `$LASTEXITCODE = 0` guard / `try-catch` on `$ErrorActionPreference = "Stop"` (and check `if ($null -ne $LASTEXITCODE -and $LASTEXITCODE -ne 0)`).
- Keep `System.Net.Http`, `System.Net.Sockets`, `System.Net.WebSockets` strictly banned across ALL Release `.deps.json` manifests, and ban `Microsoft.Web.WebView2` everywhere **except** `ProjectWall.Renderer.deps.json` (where offline `WebWallpaperHost` legitimately hosts WebView2).

- [ ] **Step 4: Build Solution in Release and test `security-audit.ps1`**

Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe build G:\ProjectWall\ProjectWall.sln -c Release; powershell -ExecutionPolicy Bypass -File G:\ProjectWall\scripts\security-audit.ps1`
Expected: Release build 0 errors; `security-audit.ps1` prints both `Privacy & offline hygiene scan passed...` AND `Stage 6 security & offline audit passed (... Release dependency manifests checked, 0 findings).`

- [ ] **Step 5: Commit UI difficulty controls, preview generator, and security audit fix**

```bash
git -C G:\ProjectWall add src/ProjectWall.UI/MainWindow.xaml src/ProjectWall.UI/MainWindow.xaml.cs src/ProjectWall.UI/InteractivePreviewGenerator.cs scripts/security-audit.ps1
git -C G:\ProjectWall commit -m "feat(ui,audit): add game difficulty controls, bundled v2 preview support, and fix Release security audit"
```

---

### Task 4: Improved & Replaced HTML5 Presets — Part 1 (`cyber_deck`, `fluid_ink`, `zen_pond`, `grand_piano`)

**Files:**
- Modify: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\cyber_deck\index.html` (+ create `project.json`, `preview.png`)
- Modify: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\fluid_ink\index.html` (+ create `project.json`, `preview.png`)
- Modify: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\zen_pond\index.html` (+ create `project.json`, `preview.png`)
- Delete: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\synth_pad\index.html`
- Delete: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\orbital_garden\index.html`
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\grand_piano\index.html`, `project.json`, `preview.png`
- Mirror to: `G:\1\ProjectWall_Wallpaper_Pack\{cyber_deck,fluid_ink,zen_pond,grand_piano}\`

- [ ] **Step 1: Build `cyber_deck` (Clean-Room Tactical Attaché Case)**
  - Implement 3D tilted case (`perspective: 1200px; rotateX(20deg)`), 28+ custom inline SVG/Canvas tactical gear icons (13 weapons, 5 ammo packs, 4 utility tools, 3 bio-vials + 6 compound recipes `GG/GGG/GR/GY/GGY/GRY`, 5 rations), animated cell highlights (`hl-empty`, `hl-item`, `hl-holding`, `hl-invalid`), 1-item swap + Esc/Undo button, rotate (`R`/wheel/right-click/edge `⟳`), Difficulty (`Standard` 4–10 / `Hardcore` 11–20 / `Professional` 21–30), Case Sizes (`S` 10×6, `M` 11×7, `L` 12×8, `XL` 15×8, `Custom` 8–20×6–15), Reshuffle (max 3), Randomize, Hide-Text/Rations toggles, WebAudio tactile SFX + toggleable ambient dark synth pad.
- [ ] **Step 2: Polish `fluid_ink` (Fluid Ink Studio)**
  - Keep dark `#04060c` additive neon palette, draw continuous velocity-aligned silk ribbons between previous and current positions, add 2-octave curl turbulence + calm ambient idle currents + minimal auto-fading Palette & Clear corner bar.
- [ ] **Step 3: Overhaul `zen_pond` (Zen Koi Pond)**
  - Render textured moss riverbed pebbles, undulating reeds, animated Voronoi caustics, veined notched lily pads with multi-petal lotus blooms, 8 articulated 12-segment spline koi fish (pectoral/caudal fins, Kohaku/Showa/Yamabuki/Asagi/Platinum markings, riverbed shadows, schooling + cursor curiosity/fleeing), refracted expanding water ripples, and toggleable WebAudio pentatonic water chimes.
- [ ] **Step 4: Build `grand_piano` (Acoustic Grand Piano)**
  - Render 30-key (C3–F5) obsidian-and-brass grand piano with 3D depressed key bevels, rising golden-cyan harmonic particle ribbons, mouse click + drag-glissando + QWERTY mapping, polyphonic multi-harmonic WebAudio synthesis + hammer strike transient + room delay, Sustain toggle, Octave `-`/`+`, Demo Auto-Play melodies, Labels toggle, and Mute.
- [ ] **Step 5: Generate `project.json` + crisp 480×270 `preview.png` for all 4 and mirror identically to `G:\1\ProjectWall_Wallpaper_Pack\`, then verify in Playwright**
  - Run headless Playwright script confirming zero console/page errors, non-blank canvas/DOM rendering, and mouse interaction response across all 4 bundles.
- [ ] **Step 6: Commit Part 1 improved HTML5 presets (and remove `synth_pad` / `orbital_garden`)**

```bash
git -C G:\ProjectWall add -A src/ProjectWall.Core/WebPresets/
git -C G:\ProjectWall commit -m "feat(web-presets): overhaul cyber_deck, fluid_ink, zen_pond; replace synth_pad with grand_piano; remove orbital_garden"
```

---

### Task 5: Improved Existing HTML5 Presets — Part 2 (`gravity_sand`, `origami_mesh`, `arcade_pinball`)

**Files:**
- Modify: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\gravity_sand\index.html` (+ `project.json`, `preview.png`)
- Modify: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\origami_mesh\index.html` (+ `project.json`, `preview.png`)
- Modify: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\arcade_pinball\index.html` (+ `project.json`, `preview.png`)
- Mirror to: `G:\1\ProjectWall_Wallpaper_Pack\{gravity_sand,origami_mesh,arcade_pinball}\`

- [ ] **Step 1: Overhaul `gravity_sand` (Gravity Sand Sandbox)**
  - Implement 13 materials (`Sand`, `Water`, `Fire`, `Lava`, `Acid`, `Plant`, `Oil`, `Gunpowder`, `Ice`, `Wood`, `Stone`, emergent `Steam/Smoke`, `Eraser`), per-cell color variation, thermal/chemical reactions (ignition, lava+water->stone+steam, acid corrosion, plant hydration growth, ice melt), Brush Size slider, Pause/Step, Gravity Flip, Glow Mode toggle, and Clear.
- [ ] **Step 2: Overhaul `origami_mesh` (Crystal Facet Mesh)**
  - Implement high-DPI jittered triangular mesh with 2D+Z spring-damper physics, per-triangle 3D normal + directional & cursor Blinn-Phong specular lighting, crisp edge highlights, damped click shockwave propagation, gentle idle wave shimmer, and 5 crystal themes (`Sapphire`, `Amethyst`, `Emerald`, `Solar Gold`, `Prismatic`).
- [ ] **Step 3: Overhaul `arcade_pinball` (Neon Brick Breaker with Difficulty Modes)**
  - Implement `Easy` / `Normal` / `Hard` difficulty modes, multi-level brick layouts, brick tiers (`Neon`, `Armored 2-3 hit` with crack overlays, `Bomb` chain-clear, `Indestructible Gold`), falling power-up capsules (`Multi-Ball`, `Wide Paddle`, `Laser`, `Fireball`), glowing ball trails, shatter particles, screen shake, combo counter, AI Auto-Pilot / Mouse Take-Control toggle, and WebAudio arcade SFX + Mute.
- [ ] **Step 4: Generate `project.json` + crisp 480×270 `preview.png` for all 3, mirror to `G:\1\ProjectWall_Wallpaper_Pack\`, and verify in Playwright**
  - Run headless Playwright script confirming zero console/page errors, difficulty switch, and mouse interaction.
- [ ] **Step 5: Commit Part 2 improved HTML5 presets**

```bash
git -C G:\ProjectWall add src/ProjectWall.Core/WebPresets/gravity_sand src/ProjectWall.Core/WebPresets/origami_mesh src/ProjectWall.Core/WebPresets/arcade_pinball
git -C G:\ProjectWall commit -m "feat(web-presets): overhaul gravity_sand, origami_mesh, and arcade_pinball with difficulty modes"
```

---

### Task 6: New Clean-Room Replicas — Part 1 (`reactor_core`, `holi_burst`, `winged_dragon`, `reptile_cursor`)

**Files:**
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\reactor_core\{index.html,project.json,preview.png}`
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\holi_burst\{index.html,project.json,preview.png}`
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\winged_dragon\{index.html,project.json,preview.png}`
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\reptile_cursor\{index.html,project.json,preview.png}`
- Mirror to: `G:\1\ProjectWall_Wallpaper_Pack\{reactor_core,holi_burst,winged_dragon,reptile_cursor}\`

- [ ] **Step 1: Build `reactor_core` (Replica of `2884135482` `科技`)**
  - Deep `#050b0d` holographic viewport with diagonal 3D-projected cylinder of 14+ counter-rotating calibrated particle/arc/gear rings flanking a molten orange/cyan fusion core lattice, animated corner telemetry HUD (`PROCESSING DATA`, `REACTOR CORE` temps, `RADIATION` percentage bars, dual-trace live waveforms), cursor 3D tilt parallax, click energy-surge wave, and HUD density toggle.
- [ ] **Step 2: Build `holi_burst` (Replica of `3440956853` Holi Burst)**
  - Pure `#000000` (plus `Auto`/`Day`/`Night` modes) powder-physics engine generating billowing multi-color Holi plumes (magenta, cyan, lime, saffron, violet, coral) with curl turbulence, `Follow Cursor` / `Random Idle` / `Always Random` modes, Speed/Size/Saturation/Lifetime controls, and explosive click color bursts.
- [ ] **Step 3: Build `winged_dragon` (Replica of `3544761534` Interactive Dragon Cursor)**
  - Pure `#000000` SVG/Canvas 40-segment articulated silver-gray dragon built from original procedural vector symbols (`Head` horns/snout, wide feathered `Fins` at joints 8 & 14, tapered `Spine` ribs), angular chaining + scale taper, pointer follow + smooth idle Lissajous figure-8 flight.
- [ ] **Step 4: Build `reptile_cursor` (Replica of `3544773177` Interactive Reptile Cursor)**
  - Pure `#000000` canvas rendering crisp `1.5px` white procedural skeletal reptile: pointed head, 6 neck segments with rib ticks, 5 pairs of multi-jointed IK stepping legs (`LimbSystem`/`LegSystem`), 45 tapering ribbed tail segments, smooth cursor crawl + automatic random patrol after 5s mouse stillness.
- [ ] **Step 5: Generate `project.json` + crisp 480×270 `preview.png` for all 4, mirror to `G:\1\ProjectWall_Wallpaper_Pack\`, and verify in Playwright**
- [ ] **Step 6: Commit Part 1 new clean-room presets**

```bash
git -C G:\ProjectWall add src/ProjectWall.Core/WebPresets/reactor_core src/ProjectWall.Core/WebPresets/holi_burst src/ProjectWall.Core/WebPresets/winged_dragon src/ProjectWall.Core/WebPresets/reptile_cursor
git -C G:\ProjectWall commit -m "feat(web-presets): add clean-room reactor_core, holi_burst, winged_dragon, and reptile_cursor"
```

---

### Task 7: New Clean-Room Replicas — Part 2 (`silk_studio`, `swarm_bugs`, `void_invaders`)

**Files:**
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\silk_studio\{index.html,project.json,preview.png}`
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\swarm_bugs\{index.html,project.json,preview.png}`
- Create: `G:\ProjectWall\src\ProjectWall.Core\WebPresets\void_invaders\{index.html,project.json,preview.png}`
- Mirror to: `G:\1\ProjectWall_Wallpaper_Pack\{silk_studio,swarm_bugs,void_invaders}\`

- [ ] **Step 1: Build `silk_studio` (Offline Replica of `823274093` Silk)**
  - Pure `#000000` additive glowing silk ribbon simulation with simplex/value noise hair-strand dynamics, zero external scripts, sleek translucent top-left control bar: `New` (clear), dual-color blend picker, Rotational Symmetry slider (`1x`–`6x`), `Mirror Across Center` toggle, `Spiral Towards Center` toggle, `Undo` / `Redo` canvas history stack, plus subtle idle auto-weave toggle.
- [ ] **Step 2: Build `swarm_bugs` (Replica of `857740563` Robot Bugs)**
  - Pure `#000000` additive canvas rendering 50 default 10-segment square-trail robotic bugs: electric cyan (`#6bf`) autonomous wandering, red (`#c66`) mutual repulsion within `50px`, and neon green (`#6c6`) rapid swarming to held mouse pointer, with collapsible `Bug Count` (`10–100`) and `Bug Size` (`1–6`) sliders.
- [ ] **Step 3: Build `void_invaders` (Clean-Room Replica of `yNzR1OIV0u` with Difficulty Modes)**
  - Original pixel-art sprites (`Star Ace` twin-wing/rotor craft vs 3 ranks of `Void Drones`, `Command Dreadnought UFO`, `Supply Drop Crates`, destructible pixel bunkers) rendered on selectable crisp pixel buffer (`270p/360p/450p/540p`) upscaled over baked multi-octave nebula + 3-layer twinkling starfield.
  - Autonomous AI pilot + blinking top-center **`CLICK TO PLAY` / `AUTO`** toggle with 20s idle timeout, mouse X steering + click/autofire, Dreadnought 2s-charge & 3s-Disintegration-Beam, `Easy`/`Normal`/`Hard` difficulty modes, zero-asset WebAudio procedural chiptune tracks + 8-bit SFX (HUD speaker mute), CRT scanlines/glow/vignette/screen-curvature, and taskbar bottom margin slider.
- [ ] **Step 4: Generate `project.json` + crisp 480×270 `preview.png` for all 3, mirror to `G:\1\ProjectWall_Wallpaper_Pack\`, and verify in Playwright**
- [ ] **Step 5: Commit Part 2 new clean-room presets**

```bash
git -C G:\ProjectWall add src/ProjectWall.Core/WebPresets/silk_studio src/ProjectWall.Core/WebPresets/swarm_bugs src/ProjectWall.Core/WebPresets/void_invaders
git -C G:\ProjectWall commit -m "feat(web-presets): add clean-room silk_studio, swarm_bugs, and void_invaders with difficulty modes"
```

---

### Task 8: Local AppData Cleanup, Automated Pack/Offline Tests, Release Build, & Full Audit

**Files:**
- Modify: `G:\ProjectWall\tests\ProjectWall.Tests\WebWallpaperTests.cs`
- Clean: `%LOCALAPPDATA%\ProjectWall\` (`web_wallpapers/2c24b07590a9fdc3`, `web_wallpapers/fa1e06bd343cdc96`, `thumbnails/web_*.gif`, `config/web_wallpapers.json`, `config/settings.json`)

- [ ] **Step 1: Add comprehensive automated pack & offline compliance tests in `WebWallpaperTests.cs`**
  - Verify all 14 `BuiltInWebPresets.All` resolve and have valid `index.html`, `project.json`, `preview.png`.
  - Scan every `WebPresets/**` file (and `G:\1\ProjectWall_Wallpaper_Pack\**` when present) asserting zero external `http://`/`https://` references, zero copyrighted brand strings (`Capcom`, `Resident Evil`, `Corki`, `Vel'Koz`, `weavesilk`), and verifying `WebWallpaperImporter.ImportFolder` succeeds on every standalone folder in `G:\1\ProjectWall_Wallpaper_Pack\`.
- [ ] **Step 2: Clean `%LOCALAPPDATA%\ProjectWall\`**
  - Remove `2c24b07590a9fdc3` (Corki Invaders) and `fa1e06bd343cdc96` (Resident Evil 4) directories + cached thumbnails + JSON entries in `web_wallpapers.json`; set `ActiveWebWallpaperId` to `null` in `settings.json` while preserving active `Static` wallpaper.
- [ ] **Step 3: Run full test suite, Release build, security audit, and Playwright smoke suite**
  - Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe test G:\ProjectWall\ProjectWall.sln` -> Expected: all tests PASS (0 failed, 0 skipped).
  - Run: `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe build G:\ProjectWall\ProjectWall.sln -c Release` -> Expected: 0 errors.
  - Run: `powershell -ExecutionPolicy Bypass -File G:\ProjectWall\scripts\security-audit.ps1` -> Expected: 0 findings on privacy scan AND Release dependency manifest check.
  - Run Playwright verification across all 14 bundles in `G:\1\ProjectWall_Wallpaper_Pack\` -> Expected: 14/14 pass with 0 console/page errors.
- [ ] **Step 4: Commit final test updates**

```bash
git -C G:\ProjectWall add tests/ProjectWall.Tests/WebWallpaperTests.cs
git -C G:\ProjectWall commit -m "test: verify 14 clean-room web presets, standalone pack imports, and offline hygiene"
```
