using System.Numerics;
using System.Runtime.InteropServices;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class ShaderEffectPresenter : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 16)]
    private struct ShaderConstants
    {
        public Vector2 Resolution;
        public float Time;
        public float DeltaTime;
        public Vector4 Mouse;
        public float ClickAge;
        public float Speed;
        public float Intensity;
        public float CursorReactive;
        public Vector4 AccentColor;
        public Vector4 CustomParams;
        public Vector4 ExtraParams;
        public Vector4 Dragon0;
        public Vector4 Dragon1;
        public Vector4 Dragon2;
        public Vector4 Dragon3;
        public Vector4 Dragon4;
        public Vector4 Dragon5;
        public Vector4 Dragon6;
        public Vector4 Dragon7;
    }

    private const string FullscreenVertexShader = """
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

    private const string CommonHeader = """
        cbuffer Constants : register(b0) {
            float2 Resolution;
            float Time;
            float DeltaTime;
            float4 Mouse;
            float ClickAge;
            float Speed;
            float Intensity;
            float CursorReactive;
            float4 AccentColor;
            float4 CustomParams;
            float4 ExtraParams;
            float4 DragonJoints[8];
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
        """;

    internal static string VertexShaderSource => FullscreenVertexShader;
    internal static IReadOnlyDictionary<string, string> ShaderSources => PixelShaders;

    private static readonly Dictionary<string, string> PixelShaders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["constellation_pulse"] = CommonHeader + """
            float distToSegment(float2 p, float2 a, float2 b) {
                float2 pa = p - a, ba = b - a;
                float h = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-5), 0.0, 1.0);
                return length(pa - ba * h);
            }

            float2 nodePos(float2 id, float t) {
                float r1 = hash21(id);
                float r2 = hash21(id + 19.7);
                return 0.5 + 0.40 * float2(sin(t * 0.45 + r1 * 6.2831), cos(t * 0.38 + r2 * 6.2831));
            }

            float3 renderPinpointStars(float2 uv, float scale, float t, float brightness) {
                float2 gv = frac(uv * scale) - 0.5;
                float2 gid = floor(uv * scale);
                float rnd = hash21(gid);
                if (rnd < 0.58) return float3(0.0, 0.0, 0.0);

                float2 offset = (float2(hash21(gid + 7.1), hash21(gid + 13.3)) - 0.5) * 0.78;
                float d = length(gv - offset);
                float twinkle = 0.65 + 0.35 * sin(t * (1.5 + rnd * 2.5) + rnd * 6.2831);
                float pin = smoothstep(0.055, 0.006, d) * twinkle * brightness;
                float3 sCol = lerp(float3(0.65, 0.80, 1.0), float3(1.0, 0.98, 0.95), hash21(gid + 3.9));
                return sCol * pin;
            }

            float3 renderConstellationLayer(
                float2 uv,
                float2 cursor,
                float2 clickPt,
                float gridScale,
                float t,
                float depthWeight,
                bool interactive)
            {
                float2 gv = frac(uv * gridScale) - 0.5;
                float2 gid = floor(uv * gridScale);

                float3 starAccum = float3(0.0, 0.0, 0.0);
                float2 pts[9];
                float starBoost[9];
                float starPresent[9];
                int idx = 0;
                [unroll]
                for (int y = -1; y <= 1; y++) {
                    [unroll]
                    for (int x = -1; x <= 1; x++) {
                        float2 nid = gid + float2(x, y);
                        float presence = hash21(nid + 5.7) > 0.16 ? 1.0 : 0.0;
                        float2 np = nodePos(nid, t) - 0.5 + float2(x, y);
                        float2 worldP = (gid + 0.5 + np) / gridScale;
                        float boost = 0.0;
                        if (interactive && CursorReactive > 0.5 && presence > 0.5) {
                            float2 toCursor = cursor - worldP;
                            float cd = length(toCursor);
                            boost = smoothstep(0.46, 0.0, cd);
                            float waveDist = abs(length(clickPt - worldP) - ClickAge * 0.42);
                            float clickPulse = exp(-waveDist * 18.0) * exp(-ClickAge * 2.1);
                            boost = saturate(boost + clickPulse * 1.15);
                            np += toCursor * smoothstep(0.46, 0.0, cd) * 0.42;
                        }
                        pts[idx] = np;
                        starBoost[idx] = boost;
                        starPresent[idx] = presence;
                        idx++;

                        if (presence > 0.5) {
                            float2 dp = gv - np;
                            float d = length(dp);
                            float twinkle = 0.78 + 0.22 * sin(t * 2.0 + hash21(nid) * 6.2831);
                            float isHero = hash21(nid + 31.1) > 0.84 ? 1.0 : 0.0;

                            // Crisp pinpoint core
                            float core = smoothstep(0.032 + boost * 0.025, 0.004, d) * twinkle;
                            float halo = exp(-d * (24.0 - boost * 10.0)) * (0.28 + boost * 0.85);

                            // Subtle 4-point diffraction spike on hero stars & cursor-activated stars
                            float flareStrength = saturate(isHero * 0.65 + boost * 0.95);
                            float spike = (exp(-abs(dp.x) * 95.0) * exp(-abs(dp.y) * 14.0)
                                         + exp(-abs(dp.y) * 95.0) * exp(-abs(dp.x) * 14.0)) * flareStrength;

                            float3 starTint = lerp(float3(0.72, 0.86, 1.0), float3(1.0, 0.95, 0.82), boost * 0.6);
                            starAccum += (starTint * (core * 1.15 + halo + spike * 0.85) + float3(1.0, 1.0, 1.0) * smoothstep(0.018, 0.0, d)) * depthWeight;
                        }
                    }
                }

                float3 lineAccum = float3(0.0, 0.0, 0.0);
                // Razor-thin constellation lines from center star to nearby neighbors
                [unroll]
                for (int i = 0; i < 9; i++) {
                    if (i != 4 && starPresent[4] > 0.5 && starPresent[i] > 0.5) {
                        float len = length(pts[4] - pts[i]);
                        float d = distToSegment(gv, pts[4], pts[i]);
                        float pairBoost = max(starBoost[4], starBoost[i]);
                        float maxLinkLen = interactive ? 1.48 : 1.28;
                        float lineMask = smoothstep(0.009 + pairBoost * 0.006, 0.001, d) * smoothstep(maxLinkLen, 0.35, len);
                        float3 lCol = lerp(float3(0.45, 0.65, 0.95), float3(0.85, 0.94, 1.0), pairBoost);
                        lineAccum += lCol * lineMask * (0.42 + pairBoost * 0.85) * depthWeight;
                    }
                }

                if (interactive) {
                    // Sparse cross-links to form natural constellation polygons
                    int aIdx[4] = { 1, 1, 3, 5 };
                    int bIdx[4] = { 3, 5, 7, 7 };
                    [unroll]
                    for (int k = 0; k < 4; k++) {
                        int ia = aIdx[k], ib = bIdx[k];
                        if (starPresent[ia] > 0.5 && starPresent[ib] > 0.5) {
                            float len = length(pts[ia] - pts[ib]);
                            float d = distToSegment(gv, pts[ia], pts[ib]);
                            float pairBoost = max(starBoost[ia], starBoost[ib]);
                            float lineMask = smoothstep(0.008 + pairBoost * 0.005, 0.001, d) * smoothstep(1.38, 0.4, len);
                            float3 lCol = lerp(float3(0.42, 0.62, 0.92), float3(0.85, 0.94, 1.0), pairBoost);
                            lineAccum += lCol * lineMask * (0.36 + pairBoost * 0.75) * depthWeight;
                        }
                    }

                    // Razor-thin interactive web from cursor to nearby stars
                    if (CursorReactive > 0.5) {
                        float2 cursorLocal = cursor * gridScale - (gid + 0.5);
                        [unroll]
                        for (int j = 0; j < 9; j++) {
                            if (starPresent[j] > 0.5) {
                                float lenToCursor = length(pts[j] - cursorLocal);
                                float dCursorLine = distToSegment(gv, pts[j], cursorLocal);
                                float cursorLink = smoothstep(0.013, 0.0015, dCursorLine) * smoothstep(2.65, 0.12, lenToCursor);
                                lineAccum += lerp(float3(0.45, 0.85, 1.0), float3(1.0, 0.88, 0.38), starBoost[j]) * cursorLink * 1.05;
                            }
                        }
                    }
                }

                return starAccum + lineAccum;
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv * float2(aspect, 1.0);
                float2 cursor = Mouse.xy * float2(aspect, 1.0);
                float2 clickPt = Mouse.zw * float2(aspect, 1.0);
                float t = Time * Speed;

                // Anchored night sky background: zero whole-sky parallax movement
                float3 col = lerp(float3(0.004, 0.007, 0.018), float3(0.008, 0.013, 0.028), input.uv.y);

                // Stationary pinpoint star dust (two depth planes)
                col += renderPinpointStars(uv, 28.0, t, 0.55) * Intensity;
                col += renderPinpointStars(uv + float2(3.7, 1.9), 16.0, t * 0.8, 0.78) * Intensity;

                // Anchored far constellation layer
                col += renderConstellationLayer(uv, cursor, clickPt, 10.5, t * 0.65 + 4.2, 0.45, false) * Intensity;

                // Anchored foreground interactive constellation layer (cursor-only interaction)
                col += renderConstellationLayer(uv, cursor, clickPt, 6.2, t, 1.08, true) * Intensity;

                // Crisp cursor starlight core & click wavefront ring
                if (CursorReactive > 0.5) {
                    float cd = length(uv - cursor);
                    col += lerp(float3(0.55, 0.88, 1.0), AccentColor.rgb, 0.35) * (exp(-cd * 34.0) * 0.62 + exp(-cd * 10.0) * 0.14) * Intensity;
                    if (ClickAge < 1.8) {
                        float ringD = abs(length(uv - clickPt) - ClickAge * 0.42);
                        col += float3(0.65, 0.90, 1.0) * exp(-ringD * 32.0) * exp(-ClickAge * 2.1) * 0.55 * Intensity;
                    }
                }

                return float4(saturate(col), 1.0);
            }
            """,

        ["liquid_aurora"] = CommonHeader + """
            float valueNoise(float2 p) {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float smoothFbm(float2 p) {
                float v = 0.0;
                float a = 0.52;
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
                [unroll]
                for (int i = 0; i < 4; i++) {
                    v += a * valueNoise(p);
                    p = mul(rot, p) * 2.05 + float2(17.1, 31.7);
                    a *= 0.5;
                }
                return v;
            }

            float3 sampleAuroraSky(float2 uv, float2 cursor, float2 clickPt, float t, float aspect) {
                // Deep Arctic gradient + soft Milky Way glow band
                float3 sky = lerp(float3(0.010, 0.020, 0.055), float3(0.028, 0.075, 0.145), pow(saturate(uv.y / 0.72), 1.4));
                float mw = exp(-pow((uv.y - (0.38 - (uv.x - 0.5) * 0.45)) * 4.5, 2.0));
                sky += float3(0.025, 0.045, 0.085) * mw;

                // Twinkling northern night stars
                float2 starCell = uv * float2(aspect * 88.0, 88.0);
                float2 sid = floor(starCell);
                float sr = hash21(sid);
                if (sr > 0.962) {
                    float sd = length(frac(starCell) - 0.5);
                    float tw = 0.55 + 0.45 * sin(t * (2.2 + sr * 4.0) + sr * 50.0);
                    sky += float3(0.82, 0.92, 1.0) * smoothstep(0.20, 0.02, sd) * tw * 0.75 * Intensity;
                }

                // Volumetric multi-curtain Aurora Borealis ribbons
                float2 p = float2((uv.x - 0.5) * aspect, uv.y);
                float2 c = float2((cursor.x - 0.5) * aspect, cursor.y);
                float cursorPull = CursorReactive > 0.5 ? exp(-dot(p - c, p - c) * 9.5) : 0.0;
                float clickShimmer = (ClickAge < 2.0) ? exp(-abs(length(p - float2((clickPt.x - 0.5) * aspect, clickPt.y)) - ClickAge * 0.5) * 14.0) * exp(-ClickAge * 1.8) : 0.0;

                float3 aurora = float3(0.0, 0.0, 0.0);
                [unroll]
                for (int layer = 0; layer < 18; layer++) {
                    float fl = (float)layer / 17.0;
                    float ySample = uv.y + fl * 0.24;
                    float bandCenter = 0.40
                        + 0.075 * sin(p.x * 2.4 + t * 0.45 + fl * 1.4)
                        + 0.045 * cos(p.x * 5.2 - t * 0.65);

                    if (CursorReactive > 0.5) {
                        bandCenter += (c.y - uv.y) * cursorPull * 0.22;
                    }

                    float distToCurtain = abs(ySample - bandCenter);
                    float waveField = smoothFbm(float2(p.x * 3.8 + fl * 0.9 + t * 0.22, t * 0.18 + fl * 2.1));
                    float rayColumn = smoothFbm(float2(p.x * 16.0 - t * 0.35 + fl * 0.4, fl * 3.0));

                    float curtainShape = exp(-distToCurtain * (13.0 - fl * 5.0)) * smoothstep(0.28, 0.78, waveField);
                    float verticalBeam = (0.45 + 0.85 * rayColumn) * exp(-fl * 1.55);

                    // Emerald base -> teal mid -> violet-magenta top fringe
                    float3 baseGreen = float3(0.10, 0.98, 0.56);
                    float3 midTeal = lerp(float3(0.14, 0.82, 0.98), AccentColor.rgb, 0.35);
                    float3 topViolet = float3(0.68, 0.26, 0.96);
                    float3 ribbonCol = lerp(baseGreen, midTeal, smoothstep(0.05, 0.45, fl));
                    ribbonCol = lerp(ribbonCol, topViolet, smoothstep(0.45, 0.95, fl));

                    aurora += ribbonCol * curtainShape * verticalBeam * (0.28 + cursorPull * 0.32 + clickShimmer * 0.45);
                }

                return sky + aurora * 1.45 * Intensity;
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;
                float t = Time * Speed * 0.75;
                float horizon = 0.68;

                float3 col;
                if (uv.y < horizon) {
                    col = sampleAuroraSky(uv, Mouse.xy, Mouse.zw, t, aspect);
                    // Crisp dark alpine ridge + subtle pine silhouette near horizon
                    float ridge = horizon - (0.045 * smoothFbm(float2(uv.x * 7.5 + 1.3, 2.0)) + 0.022 * abs(sin(uv.x * 14.0)) + 0.008 * abs(sin(uv.x * 75.0)));
                    if (uv.y > ridge) {
                        col = lerp(col * 0.15, float3(0.008, 0.015, 0.028), smoothstep(ridge, ridge + 0.012, uv.y));
                    }
                } else {
                    // Calm dark fjord lake reflection of the aurora sky
                    float depth = (uv.y - horizon) / (1.0 - horizon);
                    float rippleX = sin(uv.y * 120.0 - t * 2.6 + uv.x * 18.0) * 0.006 * (0.25 + depth);
                    float rippleY = cos(uv.y * 85.0 + t * 2.0) * 0.004 * depth;
                    float2 reflUv = float2(uv.x + rippleX, saturate(horizon - (uv.y - horizon) * 1.05 + rippleY));
                    float3 refl = sampleAuroraSky(reflUv, Mouse.xy, Mouse.zw, t, aspect);
                    float fresnel = lerp(0.55, 0.28, depth);
                    col = lerp(float3(0.006, 0.014, 0.032), refl, fresnel);

                    if (CursorReactive > 0.5) {
                        float dClick = length((uv - Mouse.zw) * float2(aspect, 1.0));
                        float ring = exp(-abs(dClick - ClickAge * 0.35) * 42.0) * exp(-ClickAge * 2.0);
                        col += float3(0.20, 0.95, 0.72) * ring * 0.45 * Intensity;
                    }
                }

                return float4(saturate(col), 1.0);
            }
            """,

        ["cyber_horizon"] = CommonHeader + """
            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;
                float t = Time * Speed;
                float2 par = CursorReactive > 0.5 ? (Mouse.xy - 0.5) * 0.08 : float2(0.0, 0.0);

                // Top-down UVs: uv.y=0 is top (sky + yellow sun), uv.y=1 is bottom (perspective grid).
                float horizon = 0.46 + par.y;
                float3 col = float3(0.04, 0.06, 0.14);

                if (uv.y < horizon) {
                    float skyT = saturate((horizon - uv.y) / max(horizon, 0.01));
                    col = lerp(AccentColor.rgb * 0.28, float3(0.03, 0.04, 0.10), skyT);
                    float2 sunCenter = float2(0.5 - par.x * 1.4, horizon - 0.14);
                    float dSun = length((uv - sunCenter) * float2(aspect, 1.0));
                    float sunMask = smoothstep(0.16, 0.153, dSun);
                    float stripes = step(0.30, frac((horizon - uv.y) * 38.0 - t * 0.25));
                    col = lerp(col, float3(0.98, 0.80, 0.08) * Intensity, sunMask * stripes);
                } else {
                    float depth = max(uv.y - horizon, 0.008);
                    float z = 0.25 / depth;
                    float x = (uv.x - 0.5 + par.x * 2.0) * aspect * z;
                    float2 g = abs(frac(float2(x, z - t * 1.8)) - 0.5);
                    float lineMask = 1.0 - smoothstep(0.0, 0.06, min(g.x, g.y));
                    float fade = smoothstep(0.0, 0.25, depth);
                    col += AccentColor.rgb * lineMask * fade * 0.95 * Intensity;
                }

                float2 clickPt = Mouse.zw;
                float dClick = length((uv - clickPt) * float2(aspect, 1.0));
                float ring = exp(-abs(dClick - ClickAge * 0.55) * 35.0) * exp(-ClickAge * 2.8);
                col += float3(0.98, 0.80, 0.08) * ring * Intensity;
                return float4(saturate(col), 1.0);
            }
            """,

        ["minimal_clock_grid"] = CommonHeader + """
            float sdBox(float2 p, float2 b) {
                float2 d = abs(p) - b;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            float digitMask(int d, int seg) {
                int table[10] = { 119, 36, 93, 109, 46, 107, 123, 37, 127, 111 };
                return ((table[clamp(d, 0, 9)] >> seg) & 1) != 0 ? 1.0 : 0.0;
            }

            float sampleDigit(float2 p, int d) {
                float w = 0.17, t = 0.036;
                float m = 1e5;
                if (digitMask(d, 0) > 0.5) m = min(m, sdBox(p - float2(0.0, -0.34), float2(w, t)));
                if (digitMask(d, 3) > 0.5) m = min(m, sdBox(p - float2(0.0,  0.00), float2(w, t)));
                if (digitMask(d, 6) > 0.5) m = min(m, sdBox(p - float2(0.0,  0.34), float2(w, t)));
                if (digitMask(d, 1) > 0.5) m = min(m, sdBox(p - float2(-w, -0.17), float2(t, 0.17)));
                if (digitMask(d, 2) > 0.5) m = min(m, sdBox(p - float2( w, -0.17), float2(t, 0.17)));
                if (digitMask(d, 4) > 0.5) m = min(m, sdBox(p - float2(-w,  0.17), float2(t, 0.17)));
                if (digitMask(d, 5) > 0.5) m = min(m, sdBox(p - float2( w,  0.17), float2(t, 0.17)));
                return smoothstep(0.015, 0.0, m);
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = (input.uv - 0.5) * float2(aspect, 1.0);
                float2 cursor = (Mouse.xy - 0.5) * float2(aspect, 1.0);

                // Minimalist radial slate vignette + subtle micro-dot matrix
                float vignette = saturate(1.0 - dot(uv * 0.72, uv * 0.72));
                float3 col = lerp(float3(0.035, 0.045, 0.085), float3(0.065, 0.085, 0.145), vignette);
                float2 dotCell = frac(uv * 16.0) - 0.5;
                float microDot = smoothstep(0.06, 0.02, length(dotCell));
                float cursorGlow = CursorReactive > 0.5 ? exp(-length(uv - cursor) * 4.0) : 0.0;
                col += AccentColor.rgb * microDot * (0.04 + cursorGlow * 0.28) * Intensity;

                int hh = (int)CustomParams.x;
                int mm = (int)CustomParams.y;
                int ss = (int)CustomParams.z;
                float2 cp = uv * 3.1;
                float clockMask = 0.0;
                clockMask += sampleDigit(cp - float2(-2.22, 0.0), hh / 10);
                clockMask += sampleDigit(cp - float2(-1.58, 0.0), hh % 10);
                clockMask += sampleDigit(cp - float2(-0.32, 0.0), mm / 10);
                clockMask += sampleDigit(cp - float2( 0.32, 0.0), mm % 10);
                clockMask += sampleDigit(cp - float2( 1.58, 0.0), ss / 10);
                clockMask += sampleDigit(cp - float2( 2.22, 0.0), ss % 10);

                float colon = smoothstep(0.05, 0.035, length(cp - float2(-0.95, -0.13)))
                            + smoothstep(0.05, 0.035, length(cp - float2(-0.95,  0.13)))
                            + smoothstep(0.05, 0.035, length(cp - float2( 0.95, -0.13)))
                            + smoothstep(0.05, 0.035, length(cp - float2( 0.95,  0.13)));

                col = lerp(col, float3(0.96, 0.98, 1.0), saturate(clockMask));
                col += float3(0.98, 0.80, 0.08) * saturate(colon) * (0.45 + 0.55 * sin(Time * Speed * 3.14159));
                return float4(saturate(col), 1.0);
            }
            """,

        ["infinity_runner"] = CommonHeader + """
            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;
                int diff = clamp((int)ExtraParams.y, 0, 2);
                float velMul = (diff == 0) ? 0.75 : (diff == 2 ? 1.38 : 1.0);
                float trackHalf = (diff == 0) ? 1.95 : (diff == 2 ? 1.38 : 1.65);

                float t = Time * Speed * velMul;
                float steer = CursorReactive > 0.5 ? (Mouse.x - 0.5) * 1.4 : sin(t * 0.7) * 0.35;
                float tilt = steer * 0.14;

                float2 p = (uv - 0.5) * float2(aspect, 1.0);
                float c = cos(tilt), s = sin(tilt);
                p = float2(p.x * c - p.y * s, p.x * s + p.y * c);

                float3 col = float3(0.01, 0.02, 0.015);
                float horizon = -0.10;
                float3 neonGreen = (diff == 2) ? float3(0.22, 0.98, 0.52) : float3(0.13, 0.92, 0.38);

                if (p.y > horizon) {
                    float depth = max(p.y - horizon, 0.012);
                    float z = 0.28 / depth;
                    float x = (p.x + steer * 0.35) * z;

                    // Perspective slope track scaled by difficulty
                    if (abs(x) < trackHalf) {
                        float2 g = abs(frac(float2(x * 1.25, z - t * 3.8)) - 0.5);
                        float gridLine = 1.0 - smoothstep(0.0, 0.055, min(g.x, g.y));
                        float edgeLine = smoothstep(0.07, 0.0, abs(abs(x) - trackHalf));
                        float fade = smoothstep(0.0, 0.22, depth);
                        col += neonGreen * (gridLine * 0.75 + edgeLine) * fade * Intensity;

                        float blockZ = frac(z * 0.18 - t * 0.68);
                        if (blockZ > 0.76 && blockZ < 0.84 && abs(x - 0.55) < 0.32) {
                            col += float3(0.96, 0.22, 0.32) * 0.85 * fade * Intensity;
                        }
                        if (diff == 2) {
                            float blockZ2 = frac(z * 0.18 - t * 0.68 + 0.50);
                            if (blockZ2 > 0.76 && blockZ2 < 0.84 && abs(x + 0.52) < 0.30) {
                                col += float3(0.98, 0.35, 0.18) * 0.85 * fade * Intensity;
                            }
                        }
                    } else {
                        float side = abs(x) - trackHalf;
                        float towerCell = floor(z * 0.6 - t * 2.28) + sign(x) * 13.0;
                        float h = 0.15 + hash21(float2(towerCell, floor(side))) * 0.35;
                        float2 tg = abs(frac(float2(side * 1.6, z * 0.6 - t * 2.28)) - 0.5);
                        float tLine = 1.0 - smoothstep(0.0, 0.06, min(tg.x, tg.y));
                        col += neonGreen * tLine * smoothstep(0.0, 0.2, depth) * 0.35 * h * Intensity;
                    }
                } else {
                    float bx = floor((p.x + steer * 0.18) * 12.0);
                    float bh = 0.06 + hash21(float2(bx, 7.0)) * 0.22;
                    if (horizon - p.y < bh) {
                        float2 bg = abs(frac(float2((p.x + steer * 0.18) * 12.0, (horizon - p.y) * 16.0)) - 0.5);
                        float bLine = 1.0 - smoothstep(0.0, 0.07, min(bg.x, bg.y));
                        col += neonGreen * bLine * 0.25 * Intensity;
                    }
                }

                // Rolling 3D wireframe neon sphere in lower-center
                float2 ballCenter = float2(steer * 0.12, 0.22);
                float2 bp = p - ballCenter;
                float r = 0.085;
                float dBall = length(bp);
                if (dBall < r) {
                    float nz = sqrt(max(0.0, r * r - dBall * dBall)) / r;
                    float3 nrm = float3(bp / r, nz);
                    float lat = abs(frac((nrm.y + t * 1.4) * 3.0) - 0.5);
                    float lon = abs(frac(atan2(nrm.x, nrm.z) * 1.273) - 0.5);
                    float wire = 1.0 - smoothstep(0.0, 0.085, min(lat, lon));
                    float rim = smoothstep(r, r - 0.014, dBall);
                    col = lerp(col, float3(0.01, 0.03, 0.015), rim * 0.9);
                    col += neonGreen * wire * 1.15 * Intensity;
                }
                col += neonGreen * exp(-abs(dBall - r) * 55.0) * 0.55 * Intensity;

                return float4(saturate(col), 1.0);
            }
            """,

        ["retro_arcade"] = CommonHeader + """
            float sampleSprite8x8(int rows[8], float2 localUv) {
                if (localUv.x < 0.0 || localUv.x >= 1.0 || localUv.y < 0.0 || localUv.y >= 1.0)
                    return 0.0;
                int px = clamp((int)(localUv.x * 8.0), 0, 7);
                int py = clamp((int)(localUv.y * 8.0), 0, 7);
                return ((rows[py] >> (7 - px)) & 1) != 0 ? 1.0 : 0.0;
            }

            float sampleDigit3x5(int d, float2 localUv) {
                if (localUv.x < 0.0 || localUv.x >= 1.0 || localUv.y < 0.0 || localUv.y >= 1.0)
                    return 0.0;
                int font[10] = {
                    31599, 9362, 29671, 29391, 23497, 31183, 31215, 29257, 31727, 31695
                };
                int px = clamp((int)(localUv.x * 3.0), 0, 2);
                int py = clamp((int)(localUv.y * 5.0), 0, 4);
                int bit = (4 - py) * 3 + (2 - px);
                return ((font[clamp(d, 0, 9)] >> bit) & 1) != 0 ? 1.0 : 0.0;
            }

            float4 main(PSIn input) : SV_TARGET {
                float2 uv = input.uv;
                float t = Time * Speed;

                // Crisp retro pixel starfield scrolling downward (+y in top-down UVs)
                float3 col = float3(0.0, 0.0, 0.0);
                float2 starGrid = float2(140.0, 90.0);
                float2 starUv = float2(uv.x, frac(uv.y - t * 0.06));
                float2 sid = floor(starUv * starGrid);
                float2 sgv = frac(starUv * starGrid);
                float sr = hash21(sid);
                if (sr > 0.965 && sgv.x < 0.55 && sgv.y < 0.55) {
                    float twinkle = 0.55 + 0.45 * sin(t * 5.0 + sr * 60.0);
                    float3 sc = (sr > 0.992) ? float3(1.0, 0.25, 0.25)
                              : (sr > 0.985) ? float3(0.25, 0.95, 1.0)
                              : (sr > 0.978) ? float3(1.0, 0.92, 0.25)
                              : float3(0.65, 0.78, 1.0);
                    col += sc * twinkle * Intensity;
                }

                // HUD: 1UP + live score at top-left (y=0.05), HIGH SCORE 20000 at top-center
                int score = max(0, (int)CustomParams.y);
                int sDigits[6] = {
                    (score / 100000) % 10, (score / 10000) % 10, (score / 1000) % 10,
                    (score / 100) % 10, (score / 10) % 10, score % 10
                };
                for (int sd = 0; sd < 6; sd++) {
                    float2 duv = (uv - float2(0.065 + sd * 0.012, 0.055)) / float2(0.009, 0.022);
                    col += float3(1.0, 1.0, 1.0) * sampleDigit3x5(sDigits[sd], duv);
                }
                int hiDigits[5] = { 2, 0, 0, 0, 0 };
                for (int hd = 0; hd < 5; hd++) {
                    float2 huv = (uv - float2(0.46 + hd * 0.012, 0.055)) / float2(0.009, 0.022);
                    col += float3(1.0, 0.25, 0.25) * sampleDigit3x5(hiDigits[hd], huv);
                }

                // Level & Difficulty indicator (top-right: E/N/H + LVL XX)
                int level = max(1, (int)ExtraParams.x);
                int diff = clamp((int)ExtraParams.y, 0, 2);
                int lvTens = (level / 10) % 10;
                int lvOnes = level % 10;
                float3 diffCol = (diff == 0) ? float3(0.22, 0.92, 0.55) : (diff == 2 ? float3(0.98, 0.25, 0.35) : float3(0.35, 0.78, 1.0));
                int diffGlyph = (diff == 0) ? 0 : (diff == 2 ? 2 : 1);
                float2 duvBadge = (uv - float2(0.845, 0.055)) / float2(0.018, 0.022);
                if (duvBadge.x >= 0.0 && duvBadge.x <= 1.0 && duvBadge.y >= 0.0 && duvBadge.y <= 1.0) {
                    int px = clamp((int)(duvBadge.x * 3.0), 0, 2);
                    int py = clamp((int)(duvBadge.y * 5.0), 0, 4);
                    int glyphBits[3] = { 31183, 23549, 23533 };
                    int bit = (4 - py) * 3 + (2 - px);
                    if (((glyphBits[diffGlyph] >> bit) & 1) != 0)
                        col += diffCol;
                }
                col += float3(0.98, 0.80, 0.08) * sampleDigit3x5(lvTens, (uv - float2(0.88, 0.055)) / float2(0.009, 0.022));
                col += float3(0.98, 0.80, 0.08) * sampleDigit3x5(lvOnes, (uv - float2(0.892, 0.055)) / float2(0.009, 0.022));

                // Alien sprites in upper formation (level-based patterns + sway)
                int bossRows[8] = { 24, 60, 126, 219, 255, 90, 165, 66 };
                int butterflyRows[8] = { 36, 126, 219, 255, 255, 126, 36, 66 };
                int beeRows[8] = { 24, 60, 126, 255, 219, 126, 36, 66 };
                int shipRows[8] = { 24, 24, 60, 60, 126, 255, 219, 129 };

                int aliveMask = (int)CustomParams.z;
                int pattern = (level - 1) % 4;
                float sway = sin(t * (1.0 + (level - 1) * 0.2)) * 0.045;

                for (int i = 0; i < 22; i++) {
                    if (((aliveMask >> i) & 1) == 0) continue;

                    float2 pos;
                    float3 alienCol;
                    int sprite[8];
                    if (i < 4) {
                        float yOff = (pattern == 2) ? 0.16 + abs((float)i - 1.5) * 0.02 : 0.18;
                        pos = float2(0.41 + i * 0.06 + sway, yOff);
                        alienCol = float3(0.22, 0.88, 0.55);
                        sprite = bossRows;
                    } else if (i < 12) {
                        int c = i - 4;
                        float yOff = (pattern == 1) ? 0.23 + abs((float)c - 3.5) * 0.016
                                   : (pattern == 2) ? 0.28 - abs((float)c - 3.5) * 0.012
                                   : 0.26;
                        pos = float2(0.31 + c * 0.054 + sway, yOff);
                        alienCol = float3(0.96, 0.22, 0.30);
                        sprite = butterflyRows;
                    } else {
                        int b = i - 12;
                        float yOff = (pattern == 3) ? 0.32 + ((b % 2) * 0.03) : 0.34;
                        pos = float2(0.26 + b * 0.053 + sway, yOff);
                        alienCol = float3(0.24, 0.56, 1.0);
                        sprite = beeRows;
                    }

                    float2 suv = (uv - (pos - float2(0.016, 0.024))) / float2(0.032, 0.048);
                    float m = sampleSprite8x8(sprite, suv);
                    if (m > 0.5) {
                        float3 accent = (i < 4) ? float3(1.0, 0.85, 0.15) : float3(0.96, 0.96, 1.0);
                        col = lerp(alienCol, accent, step(0.55, suv.y) * 0.45) * Intensity;
                    }
                }

                // Laser bolt
                if (CustomParams.w >= 0.0) {
                    float bx = floor(CustomParams.w) / 1000.0;
                    float by = frac(CustomParams.w);
                    float2 bdiff = abs(uv - float2(bx, by));
                    if (bdiff.x < 0.0025 && bdiff.y < 0.014)
                        col = float3(1.0, 0.30, 0.25) * 1.2;
                }

                // Enemy laser bolt (Normal / Hard)
                if (ExtraParams.z >= 0.0) {
                    float ex = floor(ExtraParams.z) / 1000.0;
                    float ey = frac(ExtraParams.z);
                    float2 ediff = abs(uv - float2(ex, ey));
                    if (ediff.x < 0.0032 && ediff.y < 0.015)
                        col = float3(1.0, 0.65, 0.12) * 1.3;
                }

                // Player starfighter at bottom (y=0.84) + shield flash + reserve ships
                float playerX = CustomParams.x;
                float2 puv = (uv - float2(playerX - 0.018, 0.84)) / float2(0.036, 0.055);
                if (sampleSprite8x8(shipRows, puv) > 0.5) {
                    float3 shipCol = (abs(puv.x - 0.5) < 0.15) ? float3(0.96, 0.98, 1.0) : float3(0.95, 0.22, 0.26);
                    col = lerp(shipCol, float3(1.0, 0.85, 0.25), saturate(ExtraParams.w));
                }

                for (int r = 0; r < 2; r++) {
                    float2 ruv = (uv - float2(0.035 + r * 0.032, 0.92)) / float2(0.024, 0.036);
                    if (sampleSprite8x8(shipRows, ruv) > 0.5)
                        col = float3(0.95, 0.95, 0.98);
                }

                return float4(saturate(col), 1.0);
            }
            """,

        ["white_dragon"] = CommonHeader + """
            float distSeg(float2 p, float2 a, float2 b, out float tSeg) {
                float2 pa = p - a, ba = b - a;
                tSeg = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-5), 0.0, 1.0);
                return length(pa - ba * tSeg);
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 p = (input.uv - 0.5) * float2(aspect, 1.0);
                float3 col = float3(0.0, 0.0, 0.0);

                float2 joints[16];
                [unroll]
                for (int k = 0; k < 8; k++) {
                    joints[k * 2] = DragonJoints[k].xy;
                    joints[k * 2 + 1] = DragonJoints[k].zw;
                }

                float minD = 10.0;
                float bestU = 0.0;
                float bodyMask = 0.0;
                float spineGlow = 0.0;

                [unroll]
                for (int i = 0; i < 15; i++) {
                    float tSeg;
                    float d = distSeg(p, joints[i], joints[i + 1], tSeg);
                    float u = (i + tSeg) / 15.0;
                    float radius = lerp(0.025, 0.0035, pow(u, 0.85)) * (1.0 + 0.12 * sin(u * 26.0));
                    float segMask = smoothstep(radius, radius - 0.0035, d);
                    bodyMask = max(bodyMask, segMask);
                    spineGlow = max(spineGlow, exp(-d / max(radius * 0.45, 0.002)) * (1.0 - u * 0.55));
                    if (d < minD) { minD = d; bestU = u; }

                    // Side fins / wings at shoulders (i=3) and hips (i=8)
                    if (i == 3 || i == 8) {
                        float2 dir = normalize(joints[i] - joints[i + 1] + 1e-4);
                        float2 perp = float2(-dir.y, dir.x);
                        float finLen = (i == 3) ? 0.068 : 0.044;
                        float2 finA = joints[i] + perp * finLen - dir * 0.024;
                        float2 finB = joints[i] - perp * finLen - dir * 0.024;
                        float f1t, f2t;
                        float dFin = min(distSeg(p, joints[i], finA, f1t), distSeg(p, joints[i], finB, f2t));
                        bodyMask = max(bodyMask, smoothstep(0.007, 0.002, dFin) * 0.85);
                    }
                }

                // Dragon head: snout, swept horns & whiskers
                float2 head = joints[0];
                float2 headDir = normalize(joints[0] - joints[1] + 1e-4);
                float2 headPerp = float2(-headDir.y, headDir.x);
                float2 snout = head + headDir * 0.026;
                float ht;
                float dHead = distSeg(p, head, snout, ht);
                bodyMask = max(bodyMask, smoothstep(0.020, 0.015, dHead));

                float h1t, h2t;
                float dHornL = distSeg(p, head + headPerp * 0.012, head + headPerp * 0.032 - headDir * 0.048, h1t);
                float dHornR = distSeg(p, head - headPerp * 0.012, head - headPerp * 0.032 - headDir * 0.048, h2t);
                bodyMask = max(bodyMask, smoothstep(0.0055, 0.0015, min(dHornL, dHornR)));

                // Subtle silver-white shading + crisp rim on pure black
                float3 whiteBody = lerp(float3(0.76, 0.82, 0.90), float3(1.0, 1.0, 1.0), spineGlow * 0.7 + 0.3);
                col = lerp(col, whiteBody * Intensity, bodyMask);
                col += float3(0.85, 0.90, 0.98) * exp(-minD * 48.0) * 0.22 * Intensity;

                // Glowing eyes
                float dEyeL = length(p - (head + headDir * 0.010 + headPerp * 0.010));
                float dEyeR = length(p - (head + headDir * 0.010 - headPerp * 0.010));
                float eyeGlow = exp(-min(dEyeL, dEyeR) * 180.0);
                col += AccentColor.rgb * eyeGlow * 1.4;

                // Click frost-breath shockwave from snout
                if (ClickAge < 1.5) {
                    float dBreath = length(p - snout);
                    float breath = exp(-abs(dBreath - ClickAge * 0.45) * 42.0) * exp(-ClickAge * 2.6);
                    col += float3(0.92, 0.96, 1.0) * breath * 0.8 * Intensity;
                }

                return float4(saturate(col), 1.0);
            }
            """
    };

    private readonly D3D11Presenter _presenter;
    private readonly ID3D11VertexShader _vertexShader;
    private readonly ID3D11Buffer _constantBuffer;
    private readonly Dictionary<string, ID3D11PixelShader> _pixelShaders = new(StringComparer.OrdinalIgnoreCase);
    private string _activeShaderKey = "constellation_pulse";

    public ShaderEffectPresenter(D3D11Presenter presenter)
    {
        _presenter = presenter;

        var vsBlob = Compiler.Compile(FullscreenVertexShader, "main", "FullscreenVS.hlsl", "vs_5_0");
        _vertexShader = _presenter.Device.CreateVertexShader(vsBlob.Span);

        var cbDesc = new BufferDescription
        {
            ByteWidth = (uint)Marshal.SizeOf<ShaderConstants>(),
            Usage = ResourceUsage.Dynamic,
            BindFlags = BindFlags.ConstantBuffer,
            CPUAccessFlags = CpuAccessFlags.Write
        };
        _constantBuffer = _presenter.Device.CreateBuffer(cbDesc);
    }

    public void SetPreset(string shaderKey)
    {
        var key = PixelShaders.ContainsKey(shaderKey) ? shaderKey : "constellation_pulse";
        if (!_pixelShaders.ContainsKey(key))
        {
            var psBlob = Compiler.Compile(PixelShaders[key], "main", $"{key}.hlsl", "ps_5_0");
            _pixelShaders[key] = _presenter.Device.CreatePixelShader(psBlob.Span);
        }

        _activeShaderKey = key;
    }

    public void RenderFrame(
        float timeSeconds,
        float deltaSeconds,
        float cursorX,
        float cursorY,
        float clickX,
        float clickY,
        float clickAge,
        float speed,
        float intensity,
        string accentHex,
        bool cursorReactive,
        bool syncVBlank,
        Vector4? customOverride = null,
        Vector4? extraParams = null,
        ReadOnlySpan<Vector4> dragonJoints = default)
    {
        if (!_pixelShaders.TryGetValue(_activeShaderKey, out var pixelShader))
        {
            SetPreset(_activeShaderKey);
            pixelShader = _pixelShaders[_activeShaderKey];
        }

        var now = DateTime.Now;
        var accent = ParseHexColor(accentHex);
        var constants = new ShaderConstants
        {
            Resolution = new Vector2(_presenter.TargetWidth, _presenter.TargetHeight),
            Time = timeSeconds,
            DeltaTime = deltaSeconds,
            Mouse = new Vector4(cursorX, cursorY, clickX, clickY),
            ClickAge = clickAge,
            Speed = Math.Clamp(speed, 0.2f, 2.5f),
            Intensity = Math.Clamp(intensity, 0.1f, 2.0f),
            CursorReactive = cursorReactive ? 1.0f : 0.0f,
            AccentColor = accent,
            CustomParams = customOverride ?? new Vector4(now.Hour, now.Minute, now.Second, (float)_presenter.TargetWidth / Math.Max(1, _presenter.TargetHeight)),
            ExtraParams = extraParams ?? Vector4.Zero,
            Dragon0 = dragonJoints.Length > 0 ? dragonJoints[0] : Vector4.Zero,
            Dragon1 = dragonJoints.Length > 1 ? dragonJoints[1] : Vector4.Zero,
            Dragon2 = dragonJoints.Length > 2 ? dragonJoints[2] : Vector4.Zero,
            Dragon3 = dragonJoints.Length > 3 ? dragonJoints[3] : Vector4.Zero,
            Dragon4 = dragonJoints.Length > 4 ? dragonJoints[4] : Vector4.Zero,
            Dragon5 = dragonJoints.Length > 5 ? dragonJoints[5] : Vector4.Zero,
            Dragon6 = dragonJoints.Length > 6 ? dragonJoints[6] : Vector4.Zero,
            Dragon7 = dragonJoints.Length > 7 ? dragonJoints[7] : Vector4.Zero
        };

        var ctx = _presenter.Context;
        var mapped = ctx.Map(_constantBuffer, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
        try
        {
            Marshal.StructureToPtr(constants, mapped.DataPointer, false);
        }
        finally
        {
            ctx.Unmap(_constantBuffer, 0);
        }

        ctx.OMSetRenderTargets(_presenter.RenderTargetView);
        ctx.RSSetViewport(new Viewport(0, 0, _presenter.TargetWidth, _presenter.TargetHeight, 0f, 1f));
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.IASetInputLayout(null);
        ctx.VSSetShader(_vertexShader);
        ctx.PSSetShader(pixelShader);
        ctx.PSSetConstantBuffer(0, _constantBuffer);
        ctx.Draw(3, 0);

        _presenter.SwapChain.Present(syncVBlank ? 1u : 0u, PresentFlags.None);
    }

    private static Vector4 ParseHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex.Length != 7 || hex[0] != '#')
            return new Vector4(0.145f, 0.388f, 0.922f, 1.0f);

        try
        {
            var r = Convert.ToByte(hex.Substring(1, 2), 16) / 255f;
            var g = Convert.ToByte(hex.Substring(3, 2), 16) / 255f;
            var b = Convert.ToByte(hex.Substring(5, 2), 16) / 255f;
            return new Vector4(r, g, b, 1.0f);
        }
        catch
        {
            return new Vector4(0.145f, 0.388f, 0.922f, 1.0f);
        }
    }

    public void Dispose()
    {
        foreach (var ps in _pixelShaders.Values)
            ps.Dispose();
        _pixelShaders.Clear();
        _constantBuffer.Dispose();
        _vertexShader.Dispose();
    }
}
