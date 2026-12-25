# ProjectWall — Wallpaper Suite Overhaul & Clean-Room Pack Design

**Date:** 2026-12-25  
**Base Commit:** `0190f5e` (`main`)  
**Scope:** Full clean-room wallpaper pack in `G:\1\ProjectWall_Wallpaper_Pack\`, synchronized built-in HTML5 presets in `ProjectWall`, D3D11 shader rebuild/fixes, game difficulty modes, and requested removals.

---

## 1. Intent & Goals

1. **Single Unified Folder in `G:\1`:** Create one single container folder (`G:\1\ProjectWall_Wallpaper_Pack\`) holding all **14** self-contained offline HTML5/WebAudio wallpaper folders—both the **7 improved/replaced existing presets** and the **7 newly created clean-room replicas** derived from studying `G:\1\INTERACTIVE WALLPAPER\`. Each subfolder includes `index.html`, `project.json` (`"type": "web"`), and `preview.png` so it works standalone and passes `WebWallpaperImporter` directly.
2. **Synchronized Built-In Presets in `ProjectWall`:** Ship the exact same 14 HTML5 bundles in `src/ProjectWall.Core/WebPresets/` and register them in `BuiltInWebPresets.cs`, with matching thumbnail generation in `InteractivePreviewGenerator.cs`.
3. **100% Clean-Room & Offline-First (Zero Copyright Infringement):** Replicate the visual look, animations, physics, controls, HUDs, and audio experience of the reference wallpapers using strictly original procedural/vector/pixel art, original titles/lore, and pure WebAudio synthesized sound/music—never copying third-party sprites, recordings, videos, brand names, or external network/social scripts.
4. **D3D11 Native Shader Upgrades:**
   - Anchor `constellation_pulse` (remove whole-sky parallax movement; enhance cursor-only gravitational attraction, star links, flares, and click pulses).
   - Delete `liquid_aurora` completely and build a brand-new volumetric northern lights shader from scratch.
   - Add selectable **Difficulty Modes (`Easy` / `Normal` / `Hard`)** across all games (`retro_arcade`, `infinity_runner`, `arcade_pinball`, `void_invaders`, and `cyber_deck` density/difficulty).
5. **Requested Removals:**
   - Remove user-imported copyrighted bundles (`Corki Invaders` `2c24b07590a9fdc3` and `Resident Evil 4` `fa1e06bd343cdc96`) from `%LOCALAPPDATA%\ProjectWall\` (`web_wallpapers/`, `thumbnails/`, `config/web_wallpapers.json`, and reset `ActiveWebWallpaperId` in `config/settings.json`).
   - Remove `preset_orbital_garden` from `ProjectWall` (`WebPresets/`, `BuiltInWebPresets.cs`, `InteractivePreviewGenerator.cs`, tests).
   - Remove `quantum_vortex` from `ProjectWall` (`InteractivePresets`, `ShaderEffectPresenter.cs`, `InteractivePreviewGenerator.cs`, tests).
   - Replace `preset_synth_pad` ("Neon Synth Matrix") with `preset_grand_piano` ("Acoustic Grand Piano").

---

## 2. Non-Goals & Constraints

- **Offline & Security Rules:** Zero outbound network calls (`fetch`, `XMLHttpRequest`, external `<script>`/`<link>`/`<img>`, CDN fonts). All HTML5 presets run under `https://projectwall.local/` with external requests blocked (`403`) and pass `scripts/security-audit.ps1`.
- **Privacy Hygiene:** No local `Users` home paths, emails, usernames, or machine identifiers in any source, JSON, or doc file.
- **No Shortcuts / Uncompressed Craft:** Take full care on each wallpaper's visual fidelity, responsiveness, performance (frame throttling / clean canvas loops / zero-allocation hot paths where practical), and WebAudio quality (explicit user-gesture unlock handling so audio never throws).
- **Preserve Existing Architecture:** Keep `ProjectWall.Core` / `ProjectWall.Renderer` / `ProjectWall.UI` split-process IPC, Watchdog, Effects Engine 2.0+, and existing non-targeted shaders (`cyber_horizon`, `minimal_clock_grid`, `white_dragon`) working cleanly.
- **Desktop Input Policy (`DesktopWebInputForwarder` — Engineering Call):** Preserve mouse-only forwarding (`WH_MOUSE_LL`: move, left/right down/up, mouse wheel) on the desktop rather than introducing a global `WH_KEYBOARD_LL` hook (which risks keylogger/AV heuristics and breaks desktop icon typing/`Space`/arrow navigation). Consequently, **every interactive HTML5 wallpaper must be 100% operable via mouse + scroll wheel + clickable HUD controls** when running on the desktop, while keyboard shortcuts (`WASD`/Arrows/`R`/`Space`/`Esc` in `cyber_deck`, QWERTY/`Space` in `grand_piano`, arrow/space controls in `void_invaders`) continue working automatically when opened in a focused browser/preview window.
- **Release Security Audit (`scripts/security-audit.ps1` — Engineering Call):** Fix the `$LASTEXITCODE` check after `check-privacy.ps1` (use `$LASTEXITCODE` only when set and non-zero, or check exit status cleanly without `$null -ne 0` exiting early) and scope the `Microsoft.Web.WebView2` allowance in `$forbiddenRefs` strictly to `ProjectWall.Renderer.deps.json` while keeping `System.Net.*` banned across all manifests and `WebView2` banned in `ProjectWall.Core` and `ProjectWall.UI`.
- **Local AppData Cleanup Policy (Engineering Call):** Perform a direct one-time cleanup of `%LOCALAPPDATA%\ProjectWall\` (`web_wallpapers/2c24b07590a9fdc3`, `web_wallpapers/fa1e06bd343cdc96`, their `thumbnails/web_*.gif` files, and their `config/web_wallpapers.json` entries), set `ActiveWebWallpaperId` to `null` in `config/settings.json` while leaving the existing active `Static` wallpaper (`ActiveWallpaperKind = Static` + `ActiveWallpaperPath`) intact, and ensure `TrayApplicationContext` falls back gracefully if an `ActiveWebWallpaperId` is missing on startup (rather than shipping destructive startup deletion code).

---

## 3. Architecture & Cross-Component Changes

### 3.1 Single Pack Folder & Built-In Sync
- **Standalone Root:** `G:\1\ProjectWall_Wallpaper_Pack\<folder_key>\` (the single new top-level folder under `G:\1\`, housing all 14 clean-room wallpaper subfolders together).
- **Built-In Source Root:** `G:\ProjectWall\src\ProjectWall.Core\WebPresets\<folder_key>\`
- Both roots contain identical `index.html`, `project.json`, and `preview.png` files for all 14 HTML5 wallpapers.
- Update `ProjectWall.Core.csproj` (`WebPresets\**\*` copy rule already covers subdirectories).
- Update `InteractivePreviewGenerator.cs` so `EnsurePreviewPng` prefers copying/loading the bundled `WebPresets/<folder_key>/preview.png` (using a bumped cache version key `_v2.png` so stale thumbnails regenerate cleanly) and falls back to procedural thumbnails if missing; remove `quantum_vortex`, `preset_orbital_garden`, and `preset_synth_pad` cases, and add `preset_grand_piano` + the 7 new presets + refreshed `liquid_aurora` and `constellation_pulse` previews.

### 3.2 Game Difficulty Architecture (D3D11 + HTML5)
- **Shared Core Enum (`WallpaperTypes.cs`):**
  ```csharp
  public enum GameDifficulty
  {
      Easy = 0,
      Normal = 1,
      Hard = 2
  }
  ```
- **Persistence & IPC:**
  - Add `public GameDifficulty InteractiveDifficulty { get; set; } = GameDifficulty.Normal;` to `AppSettings` (defaults safely to `Normal` when missing in older `settings.json`).
  - Add `GameDifficulty? Difficulty = null` to `EffectParamsUpdate` in `WallpaperTypes.cs`.
  - Update `TrayApplicationContext` (`UpdateEffectParams` handler and `OnFrameTick`) to store `InteractiveDifficulty`, pass `(float)_settings.InteractiveDifficulty` to `RetroArcadeState.Step(...)`, and forward `(float)_settings.InteractiveDifficulty` via `ExtraParams.y` to `ShaderEffectPresenter.RenderFrame(...)`.
- **UI Controls (`MainWindow.xaml` & `MainWindow.xaml.cs`):**
  - Inside `InteractiveControlsPanel`, add a `DifficultyCombo` (`Easy`, `Normal`, `Hard`) row visible when selecting native D3D11 game presets (`retro_arcade`, `infinity_runner`), persisting to `_settings.InteractiveDifficulty` and sending `UpdateEffectParams` over Named Pipe IPC.
- **HTML5 Game Difficulty Controls:**
  - Each HTML5 game (`arcade_pinball`, `void_invaders`, `cyber_deck`) renders a sleek, unobtrusive on-canvas/overlay difficulty selector (`Easy` / `Normal` / `Hard`, or `Standard` / `Hardcore` / `Professional` in `cyber_deck`) persisted in `localStorage` (with safe try/catch).

---

## 4. Detailed Specification — D3D11 Shaders (`ProjectWall.Renderer`)

### 4.1 `constellation_pulse` (Anchor Sky, Cursor-Only Interaction)
- **Fix:** Remove `par` camera-shift subtraction (`uv - par * ...`, `cursor - par * ...`) from star dust layers and both constellation layers so the starfield stays completely stationary.
- **Enhancement:**
  - Keep dense two-layer pinpoint star dust twinkling softly in place.
  - Around `cursor` (when `CursorReactive > 0.5`), attract foreground constellation nodes gently toward the pointer (`smoothstep` magnetic pull), illuminate connecting star-to-star polygons and cursor-to-star filaments with a smooth cyan-to-gold gradient, and boost 4-point hero diffraction spikes on energized nodes.
  - On click (`ClickAge`), emit an expanding radial ring ripple that momentarily illuminates every star and constellation edge along the wavefront.

### 4.2 `liquid_aurora` (Deleted & Rebuilt from Scratch)
- Delete the existing `liquid_aurora` HLSL code completely.
- **New Shader Architecture:**
  - **Sky Backdrop:** Deep Arctic night gradient (`#030714` zenith to `#08172b` horizon) with crisp multi-scale twinkling stars and subtle soft Milky Way glow band.
  - **Volumetric Aurora Curtains:** 20-step ray-projected vertical ribbon integration along curved wave sheets driven by smooth domain-warped FBM/sine curtains (no harsh `tri2` triangle noise). Natural vertical emission gradient: luminous emerald/mint base (`#22ff99`), flowing teal mid-curtain (`#28d7ff`), and faint violet/magenta upper fringe (`#a855f7`).
  - **Landscape Horizon & Lake Reflection:** Crisp dark alpine ridge/pine treeline silhouette around `uv.y = 0.68`, with a calm dark fjord water plane below featuring subtle horizontal wind ripples reflecting the glowing aurora overhead.
  - **Cursor Interaction:** Moving the cursor induces a localized smooth magnetic ribbon bend + intensifies local aurora luminescence along a gentle ribbon wake; clicking sends a soft northern-lights shimmer wave upward through the curtains.

### 4.3 `retro_arcade` (Difficulty Modes)
- Update `RetroArcadeState.Step(dt, cursorX, clickAge, speed, cursorReactive, GameDifficulty difficulty)` and `retro_arcade` HLSL:
  - **Easy (`0`):** `0.72x` alien sway speed, slower wave ramp (`+0.08/level`), fast auto-fire (`0.38s`), wider hit tolerance (`0.032f`), no enemy projectiles.
  - **Normal (`1`):** Baseline speed (`1.0x`), `+0.16/level` ramp, `0.62s` base fire cooldown, occasional slow enemy bolt from bottom alien row (shield flash on hit, minor score penalty `-100`).
  - **Hard (`2`):** `1.35x` alien sway & bullet cadence, faster wave ramp (`+0.24/level`), tighter hit radius (`0.021f`), frequent aimed enemy bolts rendered in HLSL (amber/magenta) that reset combo/deduct 250 pts or push level threat on hit.
- Render a compact 3-letter difficulty badge (`EZY` / `NRM` / `HRD`) beside `LVL` in the top-right HUD.

### 4.4 `infinity_runner` (Difficulty Modes)
- Read `int diff = (int)ExtraParams.y;` in `infinity_runner` HLSL:
  - **Easy (`0`):** Track half-width `1.95`, `0.75x` scroll velocity, single sparse lane obstacle.
  - **Normal (`1`):** Track half-width `1.65`, `1.0x` scroll velocity, standard alternating red gate blocks.
  - **Hard (`2`):** Track half-width `1.38`, `1.38x` scroll velocity, staggered dual-lane obstacles with subtle neon warning strobe.

---

## 5. Detailed Specification — 7 Improved / Replaced HTML5 Wallpapers

### 5.1 `cyber_deck` — CyberDeck Tactical Case *(Clean-Room Replica of `hUR08715gm`)*
- **Visuals:** 3D tilted attaché case stage (`perspective: 1200px; rotateX(20deg)`) with recessed dark grid cells (`50px` cells, `2px` gap, `12px` padding), metallic outer bevel, and dynamic perspective shadow cast beneath Z-elevated items.
- **Custom Clean-Room SVG/Canvas Sprites (Data-URI / Inline):**
  - 13 distinct tactical sci-fi weapons (`Pulse Pistol`, `Burst Sidearm`, `Precision Pistol`, `Heavy Revolver`, `Tactical SMG`, `Magnum Handcannon`, `Spec-Ops Pistol`, `Combat Scattergun`, `Auto Breacher`, `Plasma Launcher`, `Burst Carbine`, `Marksman Rifle`, `Rail Rifle`)
  - 5 ammo packs (`Pistol Cells`, `Scatter Shells`, `SMG Magazines`, `Rifle Cartridges`, `Heavy Slugs`)
  - 4 tactical utility items (`Cryo-Med Spray`, `Frag Charge`, `Flash Charge`, `Thermite Charge`)
  - 3 bio-vials + 6 compound mixtures (`Green`, `Crimson`, `Amber`, plus `GG`, `GGG`, `GR`, `GY`, `GGY`, `GRY`)
  - 5 optional ration items (`Synth Capsule`, `Gold Capsule`, `Amber Capsule`, `Holo-Koi`, `Prime Holo-Koi`)
- **Features & Controls (100% Mouse + Keyboard Compatible):**
  - Click cell/item to pick/place/swap (`1` overlapping item) or combine bio-vials (`G/R/Y` valid sets: `G, R, Y, GG, GGG, GR, GY, GGY, GRY`). Highlight styles match exact visual cues: `hl-empty` (`#ffff80` border), `hl-item` (blinking `#FFD700`), `hl-holding` (lime border + green tint), `hl-invalid` (blinking `#ff4d4d`).
  - Rotate via mouse wheel, right-click, edge floating `⟳` tab, or `R` key; undo/cancel held item via toolbar Undo button (`↶`) or `Esc`; keyboard cursor navigation (`WASD`/Arrows + `Space`) also works in focused browser/preview windows.
  - Top-right panel: `Undo ↶` (when holding/swapping), `Reshuffle ↺` (max 3 per spawn), `Randomize 🎲`, `Settings ⚙`:
    - **Difficulty (Item Density, scaled relative to 120-slot baseline):** `Standard` (4–10 items, floor 5–8), `Hardcore` (11–20, floor 8–12), `Professional` (21–30, floor 12–16).
    - **Case Sizes:** `S` (`10×6`), `M` (`11×7`), `L` (`12×8`), `XL` (`15×8`), plus `Custom` Width (`8–20`) & Height (`6–15`) sliders with live capacity/size readout.
    - **Toggles:** `Hide Text on Icons` & `Enable Rations`.
  - Top-left `?` Controls modal + hover-expanding Ambient Music bar (`🎵` + volume slider).
  - Pure WebAudio synthesized tactile UI sounds (`start`, `move`, `moveHeld`, `pick`, `place`, `rotate`, `fail`, `combine`) + moody dark ambient generative chord loop.

### 5.2 `fluid_ink` — Fluid Ink Studio *(Refined Polish)*
- Keep the existing sleek dark `#04060c` additive neon palette (`#38bdf8`, `#a78bfa`, `#22d3ee`, `#f43f5e`, `#facc15`).
- Upgrades: render smooth velocity-aligned glowing ribbon segments instead of isolated circles, add smooth 2-octave trigonometric curl field turbulence, gentle ambient idle flow plumes so the background stays graceful when untouched, and an auto-hiding corner micro-bar (Color Palette switcher + Clear).

### 5.3 `zen_pond` — Zen Koi Pond *(Major Overhaul)*
- **Environment:** Layered radial deep water (`#031824` to `#010b12`), dark riverbed stones/pebbles with soft moss tint, undulating aquatic reeds along pond edges, animated multi-octave caustic light lattice dancing over the riverbed, and 6–8 detailed veined lily pads with notched circular silhouettes and 2–3 layered lotus blooms + drifting petals.
- **Articulated Koi (8 fish):** Multi-segment spline bodies (12 segments tapering from rounded snout to narrow peduncle), undulating semi-transparent pectoral & ventral fins, sweeping forked caudal tail fin driven by body swim phase, soft dark bottom shadow offset underneath, and traditional koi patterns (`Kohaku` white/vermilion, `Showa` black/red/white, `Yamabuki` gold, `Asagi` slate-blue/orange, `Platinum`).
- **Physics & Audio:** Smooth boid-like separation + cursor awareness (gentle curiosity at medium distance, graceful dart away on click/splash), refracted concentric double-ring water ripples + tiny surface droplet sparks, and WebAudio soft water-drop + pentatonic koto chime with mute button.

### 5.4 `grand_piano` — Acoustic Grand Piano *(Replaces `synth_pad`)*
- **Visuals:** Studio grand piano keyboard spanning **2.5 octaves (C3–F5, 30 keys: 18 white + 12 black)** set inside an obsidian-and-brushed-brass frame with warm spotlight gradient, visible key depth/shadow depression on press, golden-cyan rising particle/harmonic aura ribbons above active notes, and toggleable key labels.
- **Audio Engine:** Pure WebAudio polyphonic piano synthesizer per note: weighted multi-partial oscillators (1×, 2×, 3× harmonics with subtle stereo detune), brief filtered noise hammer strike transient, velocity-sensitive lowpass decay envelope, natural release tail, and optional subtle delay/reverb bus.
- **Controls:** Mouse click + smooth drag glissando across keys, QWERTY keyboard play, **Sustain Pedal** (`Space` or toggle button), **Octave `-`/`+`**, **Demo Song Auto-Play** (built-in public-domain classic arpeggio/melody sequences), and **Volume/Mute**.

### 5.5 `gravity_sand` — Gravity Sand Sandbox *(Major Upgrade)*
- **12+ Elements:** `Sand`, `Water`, `Fire`, `Lava`, `Acid`, `Plant`, `Oil`, `Gunpowder`, `Ice`, `Wood`, `Stone`, `Steam/Smoke` (emergent) + `Eraser`.
- **Cellular Physics & Reactions:** Per-pixel color jitter (`Uint32Array` or `Uint8Array` color seed), `Fire` ignites `Oil`/`Wood`/`Gunpowder` (gunpowder chain-detonates sparks), `Lava` + `Water` -> `Stone` + rising `Steam`, `Lava`/`Fire` melts `Ice` -> `Water`, `Water` feeds `Plant` growth upward/outward, `Acid` dissolves `Stone`/`Wood`/`Sand`/`Plant` with green effervescent fizz, `Water` + `Fire` -> `Steam`.
- **UI & Visuals:** Collapsible compact top pill bar (element buttons with color swatches, Brush Size `1–12`, Pause/Step, Gravity toggle, Glow Mode toggle rendering additive embers over fire/lava/acid, Clear).

### 5.6 `origami_mesh` — Crystal Facet Mesh *(High Quality & Interactive)*
- **Geometry & Lighting:** High-DPI jittered triangular mesh (`~44px` cell spacing) with 2D spring-damper vertex displacement + `z` height field. Each triangle computes its 3D cross-product surface normal for directional key light + rim light + dynamic cursor point-light specular reflections (`Blinn-Phong`), rendering crisp jewel facets and luminous edge highlights.
- **Interaction:** Moving the pointer lifts/ripples the crystal mesh dynamically and sweeps specular gleam across nearby facets; clicking sends a traveling damped circular shockwave through the vertex springs. Includes subtle auto-shimmer idle motion and minimal corner theme switcher (`Sapphire`, `Amethyst`, `Emerald`, `Solar Gold`, `Prismatic`).

### 5.7 `arcade_pinball` — Neon Brick Breaker *(Major Upgrade + Difficulty Modes)*
- **Difficulty Modes (`Easy` / `Normal` / `Hard`):**
  - `Easy`: Wide paddle (`170px`), `0.8x` ball speed, `5` lives, frequent power-ups.
  - `Normal`: Standard paddle (`130px`), `1.0x` ball speed, `3` lives, multi-hit bricks.
  - `Hard`: Narrow paddle (`96px`), `1.32x` ball speed (ramps per bounce), `2` lives, denser armored bricks & timed speedups.
- **Gameplay & Effects:** Multi-level brick formations, Brick Tiers (`Neon 1-hit`, `Armored 2-3 hit` with crack lines, `Explosive Bomb` chain-clearing neighbors, `Indestructible Gold` bumpers), falling Power-Up capsules (`Multi-Ball`, `Wide Paddle`, `Laser Turrets`, `Fireball`), glowing ball trails, shatter particles, subtle screen shake, combo counter, **Auto-Pilot AI / Manual Control** toggle (plays cleanly as a wallpaper when idle, switches to mouse control on click/toggle), Difficulty selector + WebAudio arcade SFX + Mute.

---

## 6. Detailed Specification — 7 New Clean-Room Replicas (`G:\1\INTERACTIVE WALLPAPER`)

### 6.1 `reactor_core` — Reactor Core Telemetry HUD *(Replica of `2884135482_VSTHEMES-ORG`)*
- **Visuals:** Deep dark-teal/obsidian backdrop (`#050b0d`), diagonally oriented (`~28°`) 3D perspective particle & ring cylinder composed of 14+ concentric counter-rotating holographic rings (dotted scales, arc ticks, segmented rings, amber & cyan data beads) surrounding a blazing molten-orange/cyan fusion core lattice.
- **Corner HUD Panels:** Clean-room crisp technical panels mirroring the layout: top-left `PROCESSING DATA` telemetry header with radar ring, bottom-right `REACTOR CORE` thermal/isotope readouts, `RADIATION` animated percentage meters, and scrolling dual-trace waveforms.
- **Interactivity:** Subtle 3D tilt parallax following cursor + click energy-wave pulse through all rings + minimal HUD toggle.

### 6.2 `holi_burst` — Holi Color Burst *(Replica of `3440956853_VSTHEMES-ORG`)*
- **Visuals:** Pure `#000000` canvas (or Day/Night switchable background) with high-density glowing powder plumes erupting in vivid magenta, cyan, lime, saffron, violet, and coral. Soft radial sprites + curl-noise billowing plumes simulate volumetric colored powder clouds.
- **Controls & Modes:** Collapsible corner settings matching `3440956853`: Color (`Auto` / `Day` / `Night`), Movement (`Follow Cursor` / `Random Idle` / `Always Random`), Speed (`0.5–1.5x`), Size, Saturation, Lifetime, and click burst explosions.

### 6.3 `winged_dragon` — Winged Serpentine Dragon *(Replica of `3544761534_VSTHEMES-ORG`)*
- **Visuals:** Pure `#000000` background with a 40-segment articulated silver-gray (`#CCCCCC` -> `#333333`/`#666666`) creature built from clean-room original procedural SVG symbols (`Head` with horns/snout, wide feathered `Fins` attached at joints `8` and `14`, and tapered dorsal `Spine` ribs across the body).
- **Behavior:** Follows cursor position smoothly with angular segment chaining (`atan2` + distance constraint + progressive scale taper) and transitions smoothly into an idle Lissajous figure-8 flight around screen center when the pointer stops.

### 6.4 `reptile_cursor` — Wireframe Reptile Cursor *(Replica of `3544773177_VSTHEMES-ORG`)*
- **Visuals:** Pure `#000000` canvas with crisp `1.5px` white procedural skeletal wireframe: horned/pointed head, 6 neck segments with rib ticks, 5 pairs of articulated multi-jointed legs (`LegSystem` / `LimbSystem` inverse-kinematics stepping gait), and 45 tapering ribbed tail segments.
- **Behavior:** Smoothly accelerates, turns, and steps toward the cursor; after 5 seconds of mouse inactivity, automatically selects random screen targets and patrols naturally.

### 6.5 `silk_studio` — Silk Ribbon Studio *(Replica of `823274093_VSTHEMES-ORG`)*
- **Visuals:** Pure `#000000` additive-blending generative ribbon canvas reproducing Silk's signature glowing multi-strand flowing curves driven by coherent simplex/value noise + velocity damping. Zero external scripts/social buttons.
- **Controls:** Compact translucent top-left control dock: `New` (clear), interactive Color Ring / Dual-Color Blend selector, Rotational Symmetry slider (`1` to `6` fold), `Mirror Across Center` toggle, `Spiral Towards Center` toggle, `Undo / Redo` canvas snapshots, and gentle initial/idle ambient ribbon demo option.

### 6.6 `swarm_bugs` — Autonomous Swarm Bugs *(Replica of `857740563_VSTHEMES-ORG`)*
- **Visuals:** Pure `#000000` canvas with additive blending (`lighter`), rendering `N` (default `50`) segmented robotic bugs (10 diminishing square segments trailing a bright head node along a subtle line).
- **Behavior & Colors:**
  - Autonomous wandering in **Electric Cyan (`#6bf`)**.
  - Mutual repulsion turning **Red (`#c66`)** whenever two bugs come within avoidance threshold (`50px`).
  - Holding mouse button turns all bugs **Neon Green (`#6c6`)** and makes them ignore repulsion to swarm tightly around the cursor.
  - Collapsible top-right controls for `Bug Count` (`10–100`) and `Bug Size` (`1–6`).

### 6.7 `void_invaders` — Void Squadron Invaders *(Replica of `yNzR1OIV0u`)*
- **Clean-Room Original Pixel Art & Names:** Replace LoL/Riot IP ("Corki", "Vel'Koz") with original 100% copyright-free pixel sprites: **Star Ace** (twin-wing arcade fighter / classic rotor-craft skin toggle) vs 3 ranks of **Void Drones / Prism Octopi**, **Command Dreadnought UFO**, **Supply Drop Crates**, and **Destructible Pixel Bunkers**.
- **Exact Gameplay & Visual Stack:**
  - Low-res crisp offscreen pixel canvas (`270p / 360p / 450p / 540p`) upscaled with `image-rendering: pixelated` over baked multi-octave space nebula + 3-layer parallax twinkling stars.
  - **Autonomous AI Pilot & Mouse-Complete Manual Mode:** Plays seamlessly as a live wallpaper via smart AI (dodging incoming shots, catching supply crates, targeting nearest columns). Clicking the blinking top-center **`CLICK TO PLAY` / `AUTO`** button switches to full mouse control: fighter tracks pointer X smoothly across the canvas, left-click (or optional Autofire toggle in Settings) fires bolts, and `20s` of inactivity automatically returns control to the AI pilot (Arrow/WASD + Space also work when opened in a focused window).
  - **Command Dreadnought:** Flies across the top lane, locks on with a 2s charging reticle telegraph, and fires a massive 3s **Disintegration Beam** that destroys bunkers/fighter if not dodged.
  - **Difficulty Modes (`Easy` / `Normal` / `Hard`):**
    - `Easy`: 5 lives, `0.78×` alien step speed, slower/sparser enemy projectiles, gentler wave ramp, infrequent dreadnought beams.
    - `Normal`: 3 lives, `1.0×` speed, balanced bullet cadence, standard wave progression.
    - `Hard`: 2 lives, `1.32×` alien step speed, faster aimed enemy bolts, denser swarm ramp, and more frequent dreadnought disintegrations.
  - **Zero-Asset WebAudio Engine:** Live synthesized 8-bit SFX + multi-voice procedural chiptune background tracks (with clickable HUD speaker mute), **CRT scanlines, glow, vignette, screen curvature**, and **Taskbar Bottom Margin** slider inside a sleek HUD settings drawer.

---

## 7. Verification & Acceptance Criteria

1. **Automated Unit Tests (`dotnet test ProjectWall.sln`):**
   - Update `WebWallpaperTests.cs` to validate all **14** built-in presets resolve (`BuiltInWebPresets.All.Count == 14`), `preset_orbital_garden` & `preset_synth_pad` & `quantum_vortex` are absent (`FindById("quantum_vortex") == null`), and `GameDifficulty` works in `RetroArcadeState` and `IpcProtocol` (`UpdateEffectParams`).
   - Verify `WebWallpaperImporter.ImportFolder(...)` succeeds on every folder inside `G:\1\ProjectWall_Wallpaper_Pack\`.
2. **Shader Compilation & Build:**
   - Clean Release build (`dotnet build ProjectWall.sln -c Release`) with 0 errors and all HLSL shaders (`constellation_pulse`, rebuilt `liquid_aurora`, `retro_arcade`, `infinity_runner`, `cyber_horizon`, `minimal_clock_grid`, `white_dragon`) compiling cleanly.
3. **Security, Privacy & Offline Audit:**
   - Verify zero external URLs/CDNs (`http://` / `https://`) inside any `WebPresets/**` or `G:\1\ProjectWall_Wallpaper_Pack\**` file.
   - Verify `powershell -ExecutionPolicy Bypass -File scripts\security-audit.ps1` passes with 0 findings.
4. **Local AppData Cleanup Verification:**
   - Verify `Corki Invaders` and `Resident Evil 4` directories, thumbnails, and JSON entries are removed from `%LOCALAPPDATA%\ProjectWall\` and `settings.json` has a valid active wallpaper state.
5. **Visual / Interactive Smoke Check:**
   - Spot-check rendered HTML5 wallpapers and `preview.png` thumbnails in a real browser / WebView2 / Playwright check to verify zero JS console errors, proper layout, interactive mouse response, and crisp visuals.
