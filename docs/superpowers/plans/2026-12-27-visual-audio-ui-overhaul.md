# ProjectWall — Visual, Audio & UI Layout Overhaul (Staged Implementation Guide)

**Date:** 2026-12-27  
**Branch:** `feat/wallpaper-suite`  
**Base Commit:** `280e5a5`

This guide breaks down all remaining visual, audio, shader, and UI layout upgrades into **4 focused stages** so each stage fits comfortably within a single chat context window without rushing or losing context.

> **Important Reference Note for Stage 4:** During planning, `https://www.youtube.com/shorts/r2o7-1RJUc0` returned unavailable/private and `https://youtube.com/shorts/QQIZdo3j9Hk` had no indexed frame summary. Before implementing `white_dragon` (and if you want exact obstacle shapes for `infinity_runner`), ask the user for 1–2 screenshots or a short description of those two Shorts, or confirm the procedural design upfront.

---

## Global Rules & Verification Gate (Every Stage)

1. **100% Offline & Clean-Room:** Zero external URLs (`http://`, `https://`), CDN fonts/scripts, or copyrighted assets. All audio is procedural WebAudio (`AudioContext.resume().catch(() => {})` guarded).
2. **Mouse-Complete Desktop Input:** `DesktopWebInputForwarder` forwards mouse + scroll wheel only; every interactive wallpaper must work cleanly with mouse/HUD controls on the desktop while supporting keyboard shortcuts in focused windows.
3. **Pack Synchronization:** Any change under `src/ProjectWall.Core/WebPresets/<key>/` must be mirrored identically to `G:\1\ProjectWall_Wallpaper_Pack\<key>\` (and deleted folders removed from both).
4. **End-of-Stage Checks:** Run Release build (`dotnet build ProjectWall.sln -c Release`), full xUnit suite (`dotnet test ProjectWall.sln`), `scripts/security-audit.ps1`, and commit cleanly on `feat/wallpaper-suite` before generating the next-window prompt.

---

## Stage 1 — Deletions, Responsive WPF Library Grid, & Thumbnail Cache Hygiene

### Scope
1. **Delete `origami_mesh` ("Crystal Facet Mesh" / "Origami Crystal Mesh"):**
   - Delete `src/ProjectWall.Core/WebPresets/origami_mesh/` and `G:\1\ProjectWall_Wallpaper_Pack\origami_mesh\`.
   - Remove `"preset_origami_mesh"` from `src/ProjectWall.Core/Media/BuiltInWebPresets.cs` (`All.Count` becomes `13`).
   - Remove `"preset_origami_mesh"` fallback painter from `src/ProjectWall.UI/InteractivePreviewGenerator.cs`.
   - Update `tests/ProjectWall.Tests/WebWallpaperTests.cs` (`BuiltInWebPresets.All.Count == 13`, assert `ResolveEntry("preset_origami_mesh") is null`, plus confirm `preset_orbital_garden`, `preset_synth_pad`, and `quantum_vortex` remain `null`).
2. **Verify Prior Removals Are Clean Everywhere:**
   - Confirm zero active references to `orbital_garden`, `synth_pad`, or `quantum_vortex` in `src/` and `G:\1\ProjectWall_Wallpaper_Pack\`.
   - Clear stale `%LOCALAPPDATA%\ProjectWall\thumbnails\interactive_*.png` cache files (bump cache suffix if needed, e.g. `_v3.png`, in `InteractivePreviewGenerator.cs` and `MainWindow.xaml.cs`).
3. **Fix WPF Media Library Right-Side Empty Space (`MainWindow.xaml` & `MainWindow.xaml.cs`):**
   - **Root Cause:** `LibraryGridControl` in `src/ProjectWall.UI/MainWindow.xaml` (~line 276) uses `<WrapPanel />` with fixed `Width="236"` on `CardRoot`, leaving dead empty space on the right whenever the grid viewport width is not an exact multiple of `248px` (and when `DetailsPanel` is collapsed or resized).
   - **Fix:**
     - Replace `<WrapPanel />` with `<UniformGrid x:Name="LibraryUniformGrid" VerticalAlignment="Top" />` (or bind `Columns` via `SizeChanged` on the library `ScrollViewer` / `LibraryGridControl`).
     - In `MainWindow.xaml.cs`, handle `SizeChanged` on the library `ScrollViewer` (and call it whenever `DetailsPanel.Visibility` changes): compute `cols = Math.Max(1, (int)Math.Floor((viewportWidth + 12) / 248.0))` (tuning min/max card width ~`220–290px`) and set `LibraryUniformGrid.Columns = cols`.
     - Remove hardcoded `Width="236"` from `CardRoot` (keep `Margin="0,0,12,12"` or uniform `Margin="6"` with `-6` outer margin) so cards expand evenly across 100% of the available column width at every window size (compact, default, split with DetailsPanel open, and maximized).
4. **Verify & Commit:**
   - Build Release, run `dotnet test`, run `scripts/security-audit.ps1`, visually inspect `ProjectWall.UI.exe` at narrow/default/maximized sizes (and with DetailsPanel open/closed), then commit Stage 1.

---

## Stage 2 — HTML5 Preset Visual & Audio Overhauls (`cyber_deck`, `zen_pond`, `grand_piano`, `fluid_ink`)

### Scope
1. **`cyber_deck` — Pixel-Grid Layout Inspiration + Upgraded Tactical Art:**
   - Keep the existing attaché-case grid mechanics (drag/pick/place/swap/rotate/combine, `Standard`/`Hardcore`/`Professional`, case sizes, `prevOrigin`, `setCaseSize`).
   - Using the backpack-grid reference layout as visual inspiration (clean framed container, crisp cell sockets, prominent top bar & side action buttons), upgrade the SVG/Canvas item artwork (`weapons`, `ammo`, `med-sprays`, `grenades`, `bio-vials`, `rations`) with richer layered shading, metallic highlights, tactical grips/optics, crisp pixel/vector silhouettes, and clear slot footprints.
2. **`zen_pond` — Kyoto Koi Fish & Pond Atmosphere Upgrade:**
   - Upgrade koi fish rendering (`js/main.js`) to closely match the Zen Koi Pond Garden reference:
     - Sleek, luminous elongated koi bodies with smooth head-to-tail taper, crisp translucent white/orange/gold/calico pectoral, pelvic, dorsal ridge, and forked caudal fins, plus rich Kohaku (pure white + vivid vermilion-orange patches), Yamabuki gold, and Showa calico markings.
     - Enhance pond atmosphere: deep emerald-teal water gradient, subtle stone-bordered bank / glowing stone lantern accent in a corner, notched circular lily pads with multi-layer pink lotus blooms, and drifting red/orange maple leaves alongside surface water ripples.
3. **`grand_piano` — Realistic Studio Synthesizer / Virtual Piano Chassis (`A-23` Style):**
   - Redesign `grand_piano` (`index.html`, `css/style.css`, `js/main.js`) into a realistic studio keyboard/piano unit with settings:
     - Dark brushed anodized chassis with warm wood/slate end cheeks, subtle top bevel & reflection, and centered backlit **LCD Display** showing active note (`E5`), octave range, sustain/metronome state, and active tone preset.
     - Tactile hardware buttons & rotary/stepped controls above the keybed: **Tone Preset** (`Concert Grand`, `Warm Upright`, `Electric Rhodes`), **Sustain** (`ON/OFF`), **Octave `-`/`+`**, **Metronome** (`BPM` + `ON/OFF` click), **Labels** (`Note + Keymap` toggle), **Demo Auto-Play**, and **Volume / Mute**.
     - Realistic full 2.5–3 octave keybed with glossy white key shading, sculpted black keys with side bevel highlights, depressed-key lighting, and smooth click + drag glissando + QWERTY support.
4. **`fluid_ink` — Firecracker / Sparkle Pop WebAudio SFX:**
   - Add procedural WebAudio **firecracker / sparkle crackle** sound effects to `fluid_ink`:
     - On pointer click burst (`mousedown`): trigger a crisp multi-pop crackle cascade (short bandpass-filtered noise snaps + subtle low thump + randomized staggered micro-pops).
     - On fast drag blooms: optional gentle ember crackle ticks (rate-limited so it sounds crisp and pleasant, never harsh).
     - Add a subtle `SFX: ON / OFF` button to the auto-hiding HUD bar, with `AudioContext.resume().catch(() => {})` strictly guarded.
5. **Previews, Pack Sync & Verify:**
   - Capture fresh `480x270` `preview.png` thumbnails for the 4 updated presets, sync to `G:\1\ProjectWall_Wallpaper_Pack\`, verify 0 JS/console errors in WebView2/Edge and live Release renderer IPC, run tests + `security-audit.ps1`, and commit Stage 2.

---

## Stage 3 — D3D11 Shaders Rebuild Part 1 (`liquid_aurora`, `cyber_horizon`)

### Scope
1. **`liquid_aurora` — Delete & Rebuild as Glossy Flowing Neon Liquid (`bXAyH5wa9ps` + Neon Liquid Grid):**
   - Delete the current `["liquid_aurora"]` HLSL in `src/ProjectWall.Renderer/Rendering/ShaderEffectPresenter.cs` (lines 259–373).
   - Build a brand-new 100% procedural D3D11 HLSL shader inspired by `5K Live Wallpaper – Flowing Neon Liquid` (`bXAyH5wa9ps`) and the neon liquid search reference:
     - Deep OLED black (`#000000`–`#03050a`) base with smooth domain-warped multi-octave fluid folds.
     - Glossy, high-contrast iridescent neon liquid ribbons (electric cyan, violet-magenta, cobalt blue, and accent tint from `AccentColor`) with specular silk sheen along curved fluid ridges.
     - Smooth cursor attraction/swirl vortex + click ripple wave that perturbs the liquid ribbons cleanly at 30–60 FPS.
2. **`cyber_horizon` — Golden Sunset Cloud Ocean & Directional Water Flow:**
   - Upgrade `["cyber_horizon"]` in `src/ProjectWall.Renderer/Rendering/ShaderEffectPresenter.cs` (lines 374–410) inspired by the golden sunset-over-clouds/sea reference:
     - Warm golden-amber horizon gradient with glowing sun disc, soft volumetric sun rays, and subtle diagonal lens-flare bokeh aligned with the sun.
     - Layered volumetric cloud-sea / glistening water plane stretching to the horizon with **continuous forward motion flowing along the travel direction toward/from the horizon**, plus shimmering golden sun reflection path on the moving surface.
     - Dark layered foreground mountain/ridge silhouettes at the bottom corners with subtle cursor parallax (`CursorReactive`).
3. **Preview Painters, Tests & Verify:**
   - Update `DrawLiquidAurora` and `DrawCyberHorizon` in `src/ProjectWall.UI/InteractivePreviewGenerator.cs` (and bump thumbnail cache version so new previews generate automatically).
   - Build Release, run HLSL compilation + xUnit tests + `security-audit.ps1`, visually verify both shaders on the live Release renderer, and commit Stage 3.

---

## Stage 4 — D3D11 Upgrades Part 2 (`minimal_clock_grid` Samurai Clock, `infinity_runner`, `white_dragon`) & Final Audit

### Scope
1. **`minimal_clock_grid` — Samurai Mountain Atmospheric Clock (Large Day & Time Display):**
   - Check `ShaderEffectPresenter` `ConstantBuffer` (and `TrayApplicationContext.OnFrameTick`): extend constant buffer cleanly with local date fields (`DayOfWeek` `0..6`, `Day` `1..31`, `Month` `1..12`, `Year`) alongside `Hours`, `Minutes`, `Seconds`.
   - Rebuild `["minimal_clock_grid"]` (or keep ID `"minimal_clock_grid"` / display name `"Samurai Horizon Clock"`) inspired by the monochrome samurai reference:
     - Misty monochrome alpine mountain layers, windswept pine tree silhouette on left, central rocky peak with a lone straw-hat samurai silhouette, and softly drifting snow/ember particles + subtle cursor wind swirl.
     - **Large, crisp vector/SDF display** centered in the upper sky showing **DAY OF WEEK** (wide-tracked stylized uppercase e.g. `SUNDAY` / `THURSDAY`), **DATE** (`27 DECEMBER, 2026`), and **LARGE TIME** (`HH:MM` / `HH:MM:SS`).
2. **`infinity_runner` — 8–10 Regenerating Obstacle/Zone Variants & Progressive Speed:**
   - Upgrade `["infinity_runner"]` (`ShaderEffectPresenter.cs` + optional state struct like `RetroArcadeState` if deterministic multi-pattern regeneration & speed ramping is cleaner in C# `InfinityRunnerState.cs` passed via `ExtraParams`/buffer!):
     - Implement **8–10 distinct procedurally regenerating track/obstacle modules** (e.g., single lane barrier, split dual-gate, sweeping laser bar, staggered zig-zag blocks, center pylon, narrowing corridor, high-speed boost chevrons, alternating pulse walls, twin side-pinch, chicane gauntlet).
     - Track distance/wave progression so **speed smoothly increases** over time (and scales with `GameDifficulty`: `Easy` / `Normal` / `Hard`), with mouse X steering and visual speed-line feedback.
3. **`white_dragon` — Exact Reference Dragon Replacement (`QQIZdo3j9Hk`):**
   - Confirm exact visual reference from the user (screenshot/description of `QQIZdo3j9Hk`) before coding, then replace `["white_dragon"]` in `ShaderEffectPresenter.cs` (lines 710+) with a faithful procedural replica (silhouettes, scales/horns/wings/glow, trailing dynamics, cursor tracking, and idle orbit).
4. **Final Sync, Cleanup & Release Verification:**
   - Refresh `InteractivePreviewGenerator.cs` painters for all updated D3D11 presets and verify `G:\1\ProjectWall_Wallpaper_Pack\` sync.
   - Run `dotnet build ProjectWall.sln -c Release`, `dotnet test ProjectWall.sln`, `scripts/security-audit.ps1`, and live `ProjectWall.Renderer.exe` IPC smoke tests across every Interactive + Web preset.
   - Commit Stage 4 on `feat/wallpaper-suite`.
