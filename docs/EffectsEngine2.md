# ProjectWall — Custom Effects Engine 2.0

## Architecture Overview

Effects Engine 2.0+ replaces the single-pass static-to-dynamic shader with a modular Direct3D 11 + HLSL GPU render graph (`EffectsRenderGraph`) backed by a reusable `R11G11B10_Float` linear-HDR ping-pong target pool (`RenderTargetPool`, with `R16G16B16A16_Float` fallback). Inspired by architectural patterns from Wallpaper Engine, Lively Wallpaper, Sucrose, Piko Wallpaper, and BioniX, intermediate effect passes render at a profile-scaled internal resolution and upscale cleanly in `CompositePs` to the native swapchain—cutting VRAM and fill-rate bandwidth by up to 6x in Turbo Mode.

### Render Graph Stages

1. **Scene Preparation & Mask Binding (`SceneMaskSet`)**
   - Decodes the source static wallpaper into a D3D11 `B8G8R8A8_UNorm` texture (`t0`).
   - Generates or loads the grayscale depth map (`t1`) via `AutoDepthMapGenerator` or a user-supplied local depth image.
   - Loads optional locally supplied grayscale masks (`Motion`, `Foreground`, `Water`, `Lighting`, `Occlusion`) validated by `WallpaperValidator`, falling back to safe uniform `R8_UNorm` textures when omitted.
2. **Camera & Parallax (`CameraParallaxPs`)**
   - Applies fit-mode aspect mapping, edge-safe overscan scaling, smooth figure-8 breathing, and depth-guided 2.5D cursor parallax.
3. **Organic Motion (`OrganicMotionPs` — Living Artwork)**
   - Applies localized FBM wind/breathing deformation guided by `DepthTex`, `MotionMask`, and `FgMask` so foreground subjects stay stable while hair, cloth, and background layers move.
4. **Nature Alive (`NatureAlivePs`)**
   - Combines wind-field foliage sway with horizon water shimmer, cursor-driven water ripples, and animated underwater caustics guided by `WaterMask` / `DepthTex`.
5. **Cinematic Atmosphere (`AtmospherePs`)**
   - Renders depth-aware drifting mist, environmental haze, radial volumetric light shafts, and subtle atmospheric scattering.
6. **Living Glass (`SurfaceGlassPs`)**
   - Renders procedural refractive rain droplets, gravity-sliding water trails, and subtle surface reflections without tiled grid artifacts.
7. **Neon Energy (`LightingEnergyPs`)**
   - Applies linear-space selective luminance bloom, cursor-reactive rim lighting from surface/depth gradients, and controlled edge chromatic shift.
8. **Final Composition (`CompositePs`)**
   - Performs ACES-style tone mapping, exposure/contrast/saturation grading, subtle temporal film grain, vignette, and linear-to-sRGB output.

Disabled passes are skipped completely on the CPU/GPU at zero shader cost.

## Quality Profiles

- **Turbo (`0.55x` internal scale, 24 FPS cap):** Ultra-lightweight mode for laptops, battery, or 4K monitors with minimal GPU/VRAM draw.
- **Low (`0.65x` internal scale):** Reduced ray-march/tap counts for integrated GPUs.
- **Balanced (`0.85x` internal scale, Default):** Smooth 30/60 FPS desktop playback with lower fill-rate cost.
- **High (`1.00x` native scale):** Full-resolution passes with maximum sample counts for volumetric light shafts, bloom, and surface refraction.

## Six Effect Systems & Controls

| System | Key Controls | Relative GPU Cost |
| --- | --- | --- |
| **Scene & Camera** | `Enabled`, `ParallaxStrength`, `MotionSpeed`, `Overscan`, `CursorReactive` | Low (1–2 texture taps) |
| **Organic Motion** | `Enabled`, `BreathingStrength`, `WindStrength`, `DeformationScale` | Low (procedural FBM warp) |
| **Nature Alive** | `Enabled`, `WaterMode`, `CausticsStrength`, `FoliageSway` | Low–Medium |
| **Atmosphere** | `Enabled`, `MistStrength`, `HazeStrength`, `LightRaysStrength`, `ScatteringStrength` | Medium (stepped light shafts) |
| **Surface Effects** | `Enabled`, `RainAmount`, `TrailStrength`, `ReflectionStrength` | Medium (procedural refraction) |
| **Lighting & Energy** | `Enabled`, `BloomStrength`, `BloomThreshold`, `CursorLightStrength`, `ChromaticStrength` | Medium (multi-tap bloom + rim) |
| **Finishing** | `Exposure`, `Contrast`, `Saturation`, `FilmGrain`, `Vignette` | Low (single grading pass) |

## Curated Presets

1. **Living Portrait:** Camera + Organic Motion + subtle Lighting rim/bloom.
2. **Cinematic Landscape:** Camera + Atmosphere (mist, haze, light shafts, scattering) + subtle Lighting.
3. **Rainy Window:** Camera + subtle Motion + cool Atmosphere + Surface Glass droplets/trails/reflections.
4. **Cyberpunk:** Camera + subtle Motion + strong Lighting (selective neon bloom, cursor rim light, chromatic shift).
5. **Nature Alive:** Camera + Organic Motion + sunlit Atmosphere + Nature Alive (foliage sway, horizon water, caustics).
6. **Minimal Depth:** Clean 2.5D Camera parallax + Finishing grading only.
