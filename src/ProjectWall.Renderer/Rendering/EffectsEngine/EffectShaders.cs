namespace ProjectWall.Renderer.Rendering.EffectsEngine;

internal static class EffectShaders
{
    public const string FullscreenVertexShader = """
        struct VSOut {
            float4 pos : SV_POSITION;
            float2 uv  : TEXCOORD0;
        };

        VSOut main(uint id : SV_VertexID) {
            float2 uv = float2((id << 1) & 2, id & 2);
            VSOut o;
            o.pos = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.0, 1.0);
            o.uv = uv;
            return o;
        }
        """;

    private const string PassHeader = """
        Texture2D<float4> SrcTex       : register(t0);
        Texture2D<float>  DepthTex     : register(t1);
        Texture2D<float>  MotionMask   : register(t2);
        Texture2D<float>  FgMask       : register(t3);
        Texture2D<float>  WaterMask    : register(t4);
        Texture2D<float>  LightingMask : register(t5);
        Texture2D<float>  OcclusionMask: register(t6);
        SamplerState LinearClamp       : register(s0);

        cbuffer PassCB : register(b0) {
            float2 Resolution;
            float  Time;
            float  DeltaTime;
            float4 Mouse;
            float  ClickAge;
            float  QualityLevel;
            float  FitMode;
            float  ImageAspect;
            float4 P0;
            float4 P1;
        };

        struct PSIn {
            float4 pos : SV_POSITION;
            float2 uv  : TEXCOORD0;
        };

        float hash21(float2 p) {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float noise2d(float2 p) {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(
                lerp(hash21(i), hash21(i + float2(1.0, 0.0)), f.x),
                lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), f.x),
                f.y);
        }

        float fbm(float2 p) {
            float v = 0.0, amp = 0.5;
            [unroll]
            for (int i = 0; i < 4; i++) {
                v += amp * noise2d(p);
                p = p * 2.03 + float2(1.7, 9.2);
                amp *= 0.5;
            }
            return v;
        }
        """;

    // Pass 1: Scene Preparation + 2.5D Depth Parallax + Linearization
    // P0: x=Enabled, y=ParallaxStrength, z=MotionSpeed, w=CursorReactive
    // P1: x=Overscan
    public const string CameraParallaxPs = PassHeader + """
        float2 computeFitUv(float2 uv, float screenAspect, float imgAspect, int mode) {
            if (mode == 2) return uv;
            float2 centered = uv - 0.5;
            if (mode == 1) {
                if (imgAspect > screenAspect) centered.y *= screenAspect / imgAspect;
                else centered.x *= imgAspect / screenAspect;
                return centered + 0.5;
            }
            if (imgAspect > screenAspect) centered.x *= screenAspect / imgAspect;
            else centered.y *= imgAspect / screenAspect;
            return centered + 0.5;
        }

        float4 main(PSIn input) : SV_TARGET {
            float screenAspect = Resolution.x / max(Resolution.y, 1.0);
            float2 rawUv = computeFitUv(input.uv, screenAspect, max(ImageAspect, 0.1), (int)FitMode);
            if (rawUv.x < 0.0 || rawUv.x > 1.0 || rawUv.y < 0.0 || rawUv.y > 1.0)
                return float4(0.01, 0.015, 0.03, 1.0);

            float enabled = P0.x;
            float parallax = P0.y * enabled;
            float speed = P0.z;
            float cursorReactive = P0.w;
            float overscan = 1.0 + parallax * max(P1.x, 0.04);

            float2 baseUv = (rawUv - 0.5) / overscan + 0.5;
            float depth = DepthTex.SampleLevel(LinearClamp, clamp(baseUv, 0.002, 0.998), 0);
            float fg = FgMask.SampleLevel(LinearClamp, clamp(baseUv, 0.002, 0.998), 0);
            float effDepth = saturate(max(depth, fg * 0.85));

            float t = Time * speed;
            float2 breath = float2(sin(t * 0.52) * 0.0035, cos(t * 0.82) * 0.0025) * enabled;
            float2 mouseOffset = (cursorReactive > 0.5 && enabled > 0.5) ? (Mouse.xy - 0.5) * 0.022 : float2(0.0, 0.0);
            float2 uv = clamp(baseUv - (mouseOffset + breath) * (effDepth - 0.35) * parallax, 0.002, 0.998);

            float3 srgb = SrcTex.SampleLevel(LinearClamp, uv, 0).rgb;
            float3 linearCol = pow(max(srgb, 0.0), 2.2);
            return float4(linearCol, effDepth);
        }
        """;

    // Pass 2: Living Artwork — Depth & Motion-Mask Guided Breathing + Wind Deformation
    // P0: x=BreathingStrength, y=WindStrength, z=DeformationScale, w=MotionSpeed
    public const string OrganicMotionPs = PassHeader + """
        float4 main(PSIn input) : SV_TARGET {
            float t = Time * P0.w;
            float breathStr = P0.x;
            float windStr = P0.y;
            float defScale = P0.z;

            float depth = DepthTex.SampleLevel(LinearClamp, input.uv, 0);
            float motionAllowed = MotionMask.SampleLevel(LinearClamp, input.uv, 0);
            float fgProtect = 1.0 - FgMask.SampleLevel(LinearClamp, input.uv, 0) * 0.55;

            float radialWeight = smoothstep(0.08, 0.55, length(input.uv - 0.5));
            float maskWeight = motionAllowed * fgProtect * (0.30 + 0.70 * radialWeight);

            float n1 = fbm(input.uv * (3.2 + defScale * 2.0) + float2(t * 0.25 * (0.5 + windStr), t * 0.16));
            float n2 = fbm(input.uv * (3.2 + defScale * 2.0) + float2(6.4, t * 0.21));
            float2 windDisp = float2(n1 - 0.5, n2 - 0.5) * 0.005 * (0.4 + abs(windStr)) * defScale;

            float2 centerVec = input.uv - 0.5;
            float2 breathDisp = centerVec * sin(t * 1.1) * 0.0035 * breathStr * (0.35 + depth * 0.65);

            float2 uv = clamp(input.uv + (windDisp + breathDisp) * maskWeight, 0.002, 0.998);
            return SrcTex.SampleLevel(LinearClamp, uv, 0);
        }
        """;

    // Pass 3: Nature Alive — Foliage Sway + Water Caustics + Horizon Shimmer / Cursor Ripples
    // P0: x=WaterMode, y=CausticsStrength, z=FoliageSway, w=MotionSpeed
    // P1: x=WindStrength, y=CursorReactive
    public const string NatureAlivePs = PassHeader + """
        float4 main(PSIn input) : SV_TARGET {
            float screenAspect = Resolution.x / max(Resolution.y, 1.0);
            float t = Time * P0.w;
            int waterMode = (int)P0.x;
            float causticsStr = P0.y;
            float foliageSway = P0.z;
            float wind = P1.x;

            float waterMask = WaterMask.SampleLevel(LinearClamp, input.uv, 0);
            float motionMask = MotionMask.SampleLevel(LinearClamp, input.uv, 0);
            float2 uv = input.uv;

            if (foliageSway > 0.01) {
                float sway = sin(input.uv.y * 9.0 + t * 2.1 + wind * 2.0) * 0.0028 * foliageSway * motionMask;
                uv.x += sway;
            }

            float causticGlow = 0.0;
            float effectiveWater = max(waterMask, (waterMode == 2) ? smoothstep(0.54, 0.86, input.uv.y) : 0.0);
            if (waterMode == 1) {
                float2 clickPt = Mouse.zw;
                float dClick = length((input.uv - clickPt) * float2(screenAspect, 1.0));
                float wave = sin(dClick * 46.0 - ClickAge * 12.0) * exp(-dClick * 5.0) * exp(-ClickAge * 2.2);
                uv += normalize(input.uv - clickPt + 1e-4) * wave * 0.015;
            } else if (effectiveWater > 0.01) {
                float shimmer = sin(input.uv.y * 88.0 - t * 3.4 + sin(input.uv.x * 20.0 + t)) * 0.0065 * effectiveWater;
                uv += float2(shimmer, shimmer * 0.3);

                if (causticsStr > 0.01) {
                    float c1 = noise2d(input.uv * float2(14.0 * screenAspect, 14.0) + float2(t * 0.45, -t * 0.32));
                    float c2 = noise2d(input.uv * float2(19.0 * screenAspect, 19.0) + float2(-t * 0.35, t * 0.40));
                    causticGlow = pow(saturate(1.0 - abs(c1 - c2) * 3.2), 3.0) * effectiveWater * causticsStr * 0.32;
                }
            }

            float4 sampleCol = SrcTex.SampleLevel(LinearClamp, clamp(uv, 0.002, 0.998), 0);
            sampleCol.rgb += float3(0.18, 0.32, 0.42) * causticGlow;
            return sampleCol;
        }
        """;

    // Pass 4: Cinematic Atmosphere — Depth-Aware Mist, Haze, Light Shafts & Scattering
    // P0: x=MistStrength, y=HazeStrength, z=LightRaysStrength, w=ScatteringStrength
    // P1: x=MotionSpeed, y=WindStrength, z=CursorReactive
    public const string AtmospherePs = PassHeader + """
        float4 main(PSIn input) : SV_TARGET {
            float screenAspect = Resolution.x / max(Resolution.y, 1.0);
            float4 baseSample = SrcTex.SampleLevel(LinearClamp, input.uv, 0);
            float3 col = baseSample.rgb;
            float depth = baseSample.a;

            float mistStr = P0.x;
            float hazeStr = P0.y;
            float raysStr = P0.z;
            float scatterStr = P0.w;
            float t = Time * P1.x;
            float wind = P1.y;

            float bgMask = smoothstep(0.82, 0.18, depth);
            float3 sceneAvg = (SrcTex.SampleLevel(LinearClamp, float2(0.25, 0.35), 0).rgb
                             + SrcTex.SampleLevel(LinearClamp, float2(0.75, 0.35), 0).rgb
                             + SrcTex.SampleLevel(LinearClamp, float2(0.50, 0.65), 0).rgb) / 3.0;

            if (hazeStr > 0.01) {
                float3 hazeCol = lerp(sceneAvg * 1.1, float3(0.14, 0.19, 0.28), 0.35);
                col = lerp(col, hazeCol, saturate(bgMask * hazeStr * 0.45));
            }

            if (mistStr > 0.01) {
                float mistNoise = fbm(input.uv * float2(3.2 * screenAspect, 3.2) + float2(-wind * t * 0.15, t * 0.03));
                float lowerBias = smoothstep(0.20, 0.95, input.uv.y);
                float mistMask = saturate(mistNoise * (0.45 + 0.55 * lowerBias) * bgMask * mistStr * 0.72);
                float3 mistCol = lerp(sceneAvg * 1.25, float3(0.32, 0.40, 0.52), 0.35);
                col = lerp(col, mistCol, mistMask);
            }

            if (raysStr > 0.01) {
                int taps = (QualityLevel >= 1.5) ? 14 : (QualityLevel >= 0.5 ? 10 : 6);
                float2 origin = float2(0.5 + (P1.z > 0.5 ? (Mouse.x - 0.5) * 0.24 : 0.0), -0.10);
                float2 delta = (input.uv - origin) / (float)taps;
                float2 suv = input.uv;
                float rays = 0.0;
                float decay = 1.0;
                for (int s = 0; s < 14; s++) {
                    if (s >= taps) break;
                    suv -= delta;
                    float3 tap = SrcTex.SampleLevel(LinearClamp, clamp(suv, 0.002, 0.998), 0).rgb;
                    float occ = OcclusionMask.SampleLevel(LinearClamp, clamp(suv, 0.002, 0.998), 0);
                    float l = dot(tap, float3(0.2126, 0.7152, 0.0722));
                    rays += smoothstep(0.52, 0.95, l) * occ * decay;
                    decay *= 0.88;
                }
                float3 rayTint = lerp(float3(1.0, 0.88, 0.68), sceneAvg * 1.5 + 0.1, scatterStr * 0.5);
                col += rayTint * (rays / (float)taps) * raysStr * (0.55 + scatterStr * 0.35);
            }

            return float4(col, depth);
        }
        """;

    // Pass 5: Living Glass — Procedural Droplets, Refraction, Water Trails & Surface Reflections
    // P0: x=RainAmount, y=TrailStrength, z=ReflectionStrength, w=MotionSpeed
    // P1: x=WindStrength
    public const string SurfaceGlassPs = PassHeader + """
        float2 glassDrop(float2 uv, float t, float scale, float density, float trails) {
            float2 st = uv * float2(scale * 1.35, scale);
            float2 id = floor(st);
            float2 gv = frac(st) - 0.5;
            float n = hash21(id);
            if (n > density * 0.65) return float2(0.0, 0.0);

            float ySlide = frac(t * (0.26 + n * 0.32) + n * 7.3) - 0.5;
            float xWobble = sin(st.y * 2.2 + n * 12.0) * 0.10;
            float2 diff = gv - float2(xWobble, ySlide);
            float d = length(diff * float2(1.25, 0.72));
            float dropMask = smoothstep(0.15, 0.02, d);

            float trailMask = 0.0;
            if (trails > 0.01 && gv.y < ySlide) {
                float tx = abs(gv.x - xWobble);
                trailMask = smoothstep(0.055, 0.0, tx) * smoothstep(ySlide - 0.45, ySlide, gv.y) * trails * 0.45;
            }
            return -diff * (dropMask + trailMask) * 0.036;
        }

        float4 main(PSIn input) : SV_TARGET {
            float4 baseSample = SrcTex.SampleLevel(LinearClamp, input.uv, 0);
            float rain = P0.x;
            float trails = P0.y;
            float refl = P0.z;
            float t = Time * P0.w;
            float wind = P1.x;

            float2 uv = input.uv;
            float spec = 0.0;
            if (rain > 0.01) {
                float2 r1 = glassDrop(input.uv + float2(wind * t * 0.02, 0.0), t, 15.0, rain, trails);
                float2 r2 = glassDrop(input.uv + float2(0.41, 0.23), t * 1.32, 24.0, rain, trails * 0.6);
                float2 rTot = (r1 + r2) * rain;
                uv = clamp(uv + rTot, 0.002, 0.998);
                spec = saturate(length(rTot) * 28.0);
            }

            float3 col = SrcTex.SampleLevel(LinearClamp, uv, 0).rgb;
            col += float3(0.42, 0.56, 0.78) * spec * (0.20 + refl * 0.35);

            if (refl > 0.01) {
                float2 reflUv = clamp(float2(input.uv.x, 1.0 - input.uv.y), 0.002, 0.998);
                float3 reflCol = SrcTex.SampleLevel(LinearClamp, reflUv, 0).rgb;
                float edgeMask = smoothstep(0.25, 0.95, abs(input.uv.x - 0.5) * 1.8) * 0.16;
                col = lerp(col, reflCol * 0.65, edgeMask * refl);
            }

            return float4(col, baseSample.a);
        }
        """;

    // Pass 6: Neon Energy — Selective Linear Bloom, Reactive Cursor Light & Chromatic Edge
    // P0: x=BloomStrength, y=BloomThreshold, z=CursorLightStrength, w=ChromaticStrength
    // P1: x=CursorReactive, y=MotionSpeed
    public const string LightingEnergyPs = PassHeader + """
        float4 main(PSIn input) : SV_TARGET {
            float screenAspect = Resolution.x / max(Resolution.y, 1.0);
            float4 baseSample = SrcTex.SampleLevel(LinearClamp, input.uv, 0);
            float depth = baseSample.a;

            float bloomStr = P0.x;
            float threshold = P0.y;
            float cursorLight = P0.z;
            float chromaStr = P0.w;
            float t = Time * P1.y;

            float3 col;
            if (chromaStr > 0.01) {
                float edge = smoothstep(0.25, 0.78, length(input.uv - 0.5)) * chromaStr * 0.0028;
                float2 dir = normalize(input.uv - 0.5 + 1e-4) * edge;
                col.r = SrcTex.SampleLevel(LinearClamp, clamp(input.uv + dir, 0.002, 0.998), 0).r;
                col.g = baseSample.rgb.g;
                col.b = SrcTex.SampleLevel(LinearClamp, clamp(input.uv - dir, 0.002, 0.998), 0).b;
            } else {
                col = baseSample.rgb;
            }

            if (bloomStr > 0.01) {
                float3 bloom = float3(0.0, 0.0, 0.0);
                float2 texel = 4.0 / max(Resolution, float2(1.0, 1.0));
                [unroll]
                for (int k = 0; k < 4; k++) {
                    float2 off = float2((k == 0 || k == 2) ? -texel.x : texel.x, (k < 2) ? -texel.y : texel.y) * 2.2;
                    float3 s1 = SrcTex.SampleLevel(LinearClamp, clamp(input.uv + off, 0.002, 0.998), 0).rgb;
                    float3 s2 = SrcTex.SampleLevel(LinearClamp, clamp(input.uv + off * 2.5, 0.002, 0.998), 0).rgb;
                    float l1 = dot(s1, float3(0.2126, 0.7152, 0.0722));
                    float l2 = dot(s2, float3(0.2126, 0.7152, 0.0722));
                    bloom += s1 * smoothstep(threshold * 0.85, 1.0, l1) * 0.65
                           + s2 * smoothstep(threshold * 0.85, 1.0, l2) * 0.35;
                }
                float lMask = 1.0 + LightingMask.SampleLevel(LinearClamp, input.uv, 0) * 0.8;
                col += (bloom * 0.25) * bloomStr * lMask * (0.85 + 0.15 * sin(t * 1.4));
            }

            if (cursorLight > 0.01 && P1.x > 0.5) {
                float2 e = 2.0 / max(Resolution, float2(1.0, 1.0));
                float dL = DepthTex.SampleLevel(LinearClamp, clamp(input.uv - float2(e.x, 0.0), 0.002, 0.998), 0);
                float dR = DepthTex.SampleLevel(LinearClamp, clamp(input.uv + float2(e.x, 0.0), 0.002, 0.998), 0);
                float dU = DepthTex.SampleLevel(LinearClamp, clamp(input.uv - float2(0.0, e.y), 0.002, 0.998), 0);
                float dD = DepthTex.SampleLevel(LinearClamp, clamp(input.uv + float2(0.0, e.y), 0.002, 0.998), 0);
                float3 nrm = normalize(float3((dL - dR) * 16.0, (dU - dD) * 16.0, 1.0));
                float3 lDir = normalize(float3((Mouse.x - input.uv.x) * screenAspect, Mouse.y - input.uv.y, 0.45));
                float ndotl = saturate(dot(nrm, lDir));
                float falloff = exp(-length((input.uv - Mouse.xy) * float2(screenAspect, 1.0)) * 2.2);
                col += (col * 0.55 + float3(0.10, 0.16, 0.28)) * pow(ndotl, 2.4) * falloff * cursorLight * 0.75;
            }

            return float4(col, depth);
        }
        """;

    // Pass 7: Final Composition — Exposure, Contrast, Saturation, Vignette, Grain & Linear->sRGB
    // P0: x=Exposure, y=Contrast, z=Saturation, w=FilmGrain
    // P1: x=Vignette
    public const string CompositePs = PassHeader + """
        float4 main(PSIn input) : SV_TARGET {
            float3 col = SrcTex.SampleLevel(LinearClamp, input.uv, 0).rgb;

            col *= max(P0.x, 0.2);
            // Soft Reinhard-style highlight rolloff in linear space before sRGB encoding
            col = col / (1.0 + col * 0.18);

            float3 srgb = pow(max(col, 0.0), 1.0 / 2.2);

            float luma = dot(srgb, float3(0.2126, 0.7152, 0.0722));
            srgb = lerp(float3(luma, luma, luma), srgb, P0.z);
            srgb = (srgb - 0.5) * P0.y + 0.5;

            if (P1.x > 0.001) {
                float d = length(input.uv - 0.5);
                srgb *= saturate(1.0 - smoothstep(0.40, 0.92, d) * P1.x);
            }

            if (P0.w > 0.001) {
                float grain = (hash21(input.uv * Resolution + frac(Time * 23.0) * 100.0) - 0.5) * P0.w;
                srgb += grain;
            }

            return float4(saturate(srgb), 1.0);
        }
        """;
}
