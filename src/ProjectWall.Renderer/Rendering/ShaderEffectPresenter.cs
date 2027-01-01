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
        public Vector4 DateParams;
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
            float4 DateParams;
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
            float quinticNoise(float2 p) {
                float2 i = floor(p) + float2(17.31, 41.17);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fluidFbm(float2 p) {
                float v = 0.0;
                float a = 0.58;
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
                [unroll]
                for (int i = 0; i < 3; i++) {
                    v += a * (quinticNoise(p) - 0.5);
                    p = mul(rot, p) * 1.92 + float2(11.3, 27.9);
                    a *= 0.38;
                }
                return v;
            }

            float evalLiquid(float2 p, float t, int styleIdx, out float2 q, out float2 r) {
                float warp1 = (styleIdx == 1) ? 1.56 : (styleIdx == 3 ? 1.24 : 1.38);
                float warp2 = (styleIdx == 5) ? 1.64 : (styleIdx == 4 ? 1.30 : 1.48);
                float freqMul = (styleIdx == 2) ? 1.22 : (styleIdx == 5 ? 1.36 : 0.88);

                q = float2(
                    fluidFbm(p * freqMul + float2(t * 0.13, -t * 0.08)),
                    fluidFbm(p * freqMul + float2(-t * 0.10 + 5.2, t * 0.12 + 1.7))
                );
                q += 0.20 * float2(sin(p.y * 1.25 + t * 0.30), cos(p.x * 1.15 - t * 0.25));

                float2 p1 = p + warp1 * q;
                r = float2(
                    fluidFbm(p1 * 1.10 + float2(-t * 0.15 + 3.4, t * 0.11 + 8.1)),
                    fluidFbm(p1 * 1.10 + float2(t * 0.12 + 9.2, -t * 0.14 + 2.8))
                );
                r += 0.14 * float2(sin(q.y * 3.8 - t * 0.32), cos(q.x * 3.8 + t * 0.28));

                float2 p2 = p + warp2 * r + 0.32 * q;
                float f = fluidFbm(p2 * 1.05 + float2(t * 0.09, -t * 0.07));
                if (styleIdx == 2) {
                    f += 0.22 * sin(p2.x * 2.5 + t * 0.3) * cos(p2.y * 2.5 - t * 0.25);
                } else if (styleIdx == 5) {
                    f += 0.28 * abs(sin(p2.x * 1.85 - p2.y * 1.45 + f * 3.2 + t * 0.22));
                } else {
                    f += 0.26 * sin(p2.x * 1.55 - p2.y * 1.25 + f * 3.0 + t * 0.24);
                }
                return f;
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 p = (input.uv - 0.5) * float2(aspect, 1.0) * 1.85;
                float2 cursor = (Mouse.xy - 0.5) * float2(aspect, 1.0) * 1.85;
                float2 clickP = (Mouse.zw - 0.5) * float2(aspect, 1.0) * 1.85;
                float t = Time * Speed * 0.85;
                int styleIdx = clamp((int)round(ExtraParams.z), 0, 5);

                float cursorGlow = 0.0;
                float clickPulse = 0.0;
                if (CursorReactive > 0.5) {
                    float2 toP = p - cursor;
                    float dc = length(toP);
                    float swirlInfluence = exp(-dc * dc * 2.3);
                    float angle = swirlInfluence * 1.15;
                    float sa = sin(angle);
                    float ca = cos(angle);
                    float2 rotated = float2(toP.x * ca - toP.y * sa, toP.x * sa + toP.y * ca);
                    p = cursor + lerp(toP, rotated * (1.0 - 0.14 * swirlInfluence), swirlInfluence);
                    cursorGlow = exp(-dc * 2.4);

                    if (ClickAge < 2.4) {
                        float2 fromClick = p - clickP;
                        float dClick = length(fromClick);
                        float radius = ClickAge * 0.85;
                        float wave = exp(-abs(dClick - radius) * 7.5) * exp(-ClickAge * 1.55);
                        float2 dirClick = fromClick / max(dClick, 1e-4);
                        p += dirClick * sin((dClick - radius) * 18.0) * wave * 0.085;
                        clickPulse = wave;
                    }
                }

                float2 q, r, qUnused, rUnused;
                float eps = 0.009;
                float f0 = evalLiquid(p, t, styleIdx, q, r);
                float fx = evalLiquid(p + float2(eps, 0.0), t, styleIdx, qUnused, rUnused);
                float fy = evalLiquid(p + float2(0.0, eps), t, styleIdx, qUnused, rUnused);

                float2 grad = float2(fx - f0, fy - f0) / eps;
                float normalTilt = (styleIdx == 5) ? 1.75 : (styleIdx == 4 ? 1.05 : 1.35);
                float3 N = normalize(float3(-grad.x * normalTilt, -grad.y * normalTilt, 1.0));

                float phaseMul = (styleIdx == 5) ? 8.2 : (styleIdx == 4 ? 5.1 : 6.4);
                float phase = f0 * phaseMul + (r.x - r.y) * 1.9;
                float ridgePow = (styleIdx == 5) ? 4.8 : (styleIdx == 4 ? 2.4 : 3.4);
                float ridge = exp(-pow(sin(phase) * ridgePow, 2.0));
                float silkVeil = pow(saturate(0.5 + 0.5 * cos(phase * 0.5 + 0.85)), (styleIdx == 4) ? 2.6 : 4.2);
                float rimFilament = exp(-pow(sin(phase * 2.0 + 0.65) * 5.2, 2.0));

                float3 L1 = normalize(float3(0.55, -0.72, 0.45));
                float3 L2 = normalize(float3(-0.68, 0.52, 0.52));
                float3 H1 = normalize(L1 + float3(0.0, 0.0, 1.0));
                float3 H2 = normalize(L2 + float3(0.0, 0.0, 1.0));
                float specPow = (styleIdx == 3) ? 38.0 : (styleIdx == 1 ? 28.0 : (styleIdx == 4 ? 12.0 : 22.0));
                float spec1 = pow(saturate(dot(N, H1)), specPow);
                float spec2 = pow(saturate(dot(N, H2)), 16.0);
                float fresnel = pow(1.0 - saturate(N.z), 2.5);

                float mixA = saturate(0.5 + 0.5 * sin(f0 * 4.4 + q.x * 2.6 + t * 0.14));
                float mixB = saturate(0.5 + 0.5 * cos(r.y * 3.4 - f0 * 2.8 - t * 0.11));

                float3 cA = float3(0.05, 0.24, 0.98);
                float3 cB = float3(0.00, 0.90, 1.00);
                float3 cC = float3(0.54, 0.14, 0.98);
                float3 cD = float3(0.96, 0.18, 0.56);

                if (styleIdx == 1) {
                    // Molten Gold / Copper Magma
                    cA = float3(0.45, 0.10, 0.02);
                    cB = float3(0.98, 0.58, 0.08);
                    cC = float3(1.00, 0.84, 0.28);
                    cD = float3(0.95, 0.24, 0.08);
                } else if (styleIdx == 2) {
                    // Bioluminescent Tide
                    cA = float3(0.02, 0.26, 0.24);
                    cB = float3(0.08, 0.92, 0.62);
                    cC = float3(0.04, 0.68, 0.88);
                    cD = float3(0.48, 1.00, 0.78);
                } else if (styleIdx == 3) {
                    // Iridescent Chrome
                    float irid = f0 * 4.5 + fresnel * 3.2;
                    cA = float3(0.24, 0.28, 0.36);
                    cB = 0.55 + 0.45 * cos(irid + float3(0.0, 2.1, 4.2));
                    cC = float3(0.75, 0.84, 0.96);
                    cD = 0.50 + 0.45 * sin(irid * 1.4 + float3(1.0, 3.0, 5.0));
                } else if (styleIdx == 4) {
                    // Plasma Velvet
                    cA = float3(0.28, 0.02, 0.16);
                    cB = float3(0.92, 0.14, 0.42);
                    cC = float3(0.58, 0.10, 0.86);
                    cD = float3(1.00, 0.46, 0.64);
                } else if (styleIdx == 5) {
                    // Frost Prism
                    cA = float3(0.08, 0.24, 0.62);
                    cB = float3(0.42, 0.86, 1.00);
                    cC = float3(0.86, 0.96, 1.00);
                    cD = float3(0.32, 0.52, 0.98);
                }

                float3 neonBase = lerp(cA, cB, smoothstep(0.18, 0.82, mixA));
                neonBase = lerp(neonBase, cC, mixB * 0.52);
                neonBase = lerp(neonBase, cD, pow(mixA * mixB, 1.8) * 0.55);
                if (styleIdx == 0)
                    neonBase = lerp(neonBase, AccentColor.rgb, 0.30);

                float bodyEnergy = ridge * 0.96 + silkVeil * 0.32 + rimFilament * 0.45;
                float foldGate = smoothstep(styleIdx == 4 ? 0.10 : 0.16, 0.82, ridge + rimFilament * 0.55 + fresnel * 0.38);

                float3 specCol1 = lerp(float3(0.88, 0.97, 1.0), neonBase * 1.1 + 0.35, 0.30);
                float3 specCol2 = lerp(cD, float3(1.0, 0.82, 0.48), 0.52);

                float3 col = float3(0.001, 0.002, 0.006) * foldGate;
                col += neonBase * bodyEnergy * foldGate * (0.90 + fresnel * 0.85);
                col += specCol1 * spec1 * foldGate * ((styleIdx == 3 ? 0.72 : 0.35) + ridge * 0.95 + rimFilament * 0.55);
                col += specCol2 * spec2 * foldGate * (0.22 + fresnel * 0.70);

                if (CursorReactive > 0.5) {
                    col *= (1.0 + cursorGlow * 0.58);
                    col += lerp(cB, AccentColor.rgb, 0.35) * cursorGlow * 0.14;
                    if (ClickAge < 2.4) {
                        float3 pulseTint = lerp(cB, cD, 0.5 + 0.5 * sin(ClickAge * 3.8));
                        col += pulseTint * clickPulse * 0.78;
                    }
                }

                col *= Intensity;
                col = col / (1.0 + col * 0.32);
                return float4(saturate(col), 1.0);
            }
            """,

        ["cyber_horizon"] = CommonHeader + """
            float smoothValNoise(float2 p) {
                float2 i = floor(p) + float2(23.1, 37.7);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float cloudOceanFbm(float2 p) {
                float v = 0.0;
                float a = 0.54;
                float2x2 rot = float2x2(0.84, 0.54, -0.54, 0.84);
                [unroll]
                for (int i = 0; i < 4; i++) {
                    float d = smoothValNoise(p) * 2.0 - 1.0;
                    float billow = 1.0 - sqrt(d * d + 0.045);
                    v += a * billow;
                    p = mul(rot, p) * 2.04 + float2(13.7, 29.1);
                    a *= 0.48;
                }
                return v;
            }

            float oceanWaveH(float2 wp, float t) {
                float w = 0.0;
                w += sin(wp.y * 2.2 + wp.x * 0.65 - t * 1.9) * 0.28;
                w += sin(wp.y * 4.6 - wp.x * 1.45 - t * 2.7) * 0.14;
                w += (cloudOceanFbm(wp * float2(0.85, 1.35) + float2(0.0, t * 0.35)) - 0.5) * 0.52;
                return w;
            }

            float sdSeg2(float2 p, float2 a, float2 b) {
                float2 pa = p - a, ba = b - a;
                float h = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-6), 0.0, 1.0);
                return length(pa - ba * h);
            }

            float sdBox2(float2 p, float2 b) {
                float2 d = abs(p) - b;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;
                float t = Time * Speed;
                float2 par = CursorReactive > 0.5 ? (Mouse.xy - 0.5) * float2(0.055, 0.030) : float2(0.0, 0.0);

                float horizon = 0.41 + par.y * 0.50;
                float2 sunPos = float2(0.50 - par.x * 0.72, horizon - 0.125 - par.y * 0.26);

                float skyY = saturate((horizon - uv.y) / max(horizon, 0.01));
                float3 upperSlate = float3(0.24, 0.42, 0.62);
                float3 midPeach = float3(0.94, 0.58, 0.36);
                float3 horizonGold = lerp(float3(1.00, 0.78, 0.40), AccentColor.rgb, 0.14);

                float3 skyCol = lerp(horizonGold, midPeach, smoothstep(0.0, 0.40, skyY));
                skyCol = lerp(skyCol, upperSlate, smoothstep(0.32, 0.96, skyY));
                float sunXGlow = exp(-pow((uv.x - sunPos.x) * 2.0, 2.0)) * exp(-abs(uv.y - horizon) * 4.2);
                skyCol += float3(0.32, 0.16, 0.04) * sunXGlow;

                // Soft horizon cloud wisps
                if (uv.y < horizon) {
                    float cN = cloudOceanFbm(float2(uv.x * 3.8 + t * 0.015, skyY * 5.2));
                    float cloudMask = smoothstep(0.55, 0.92, cN) * smoothstep(0.05, 0.48, skyY) * smoothstep(0.95, 0.35, skyY);
                    skyCol = lerp(skyCol, lerp(float3(0.98, 0.74, 0.54), float3(0.52, 0.58, 0.68), skyY), cloudMask * 0.34);
                }

                float2 sd = (uv - sunPos) * float2(aspect, 1.0);
                float rSun = length(sd);
                float ang = atan2(sd.y, sd.x);

                float sunCore = smoothstep(0.045, 0.010, rSun);
                float corona = exp(-rSun * 14.0) * 0.85 + exp(-rSun * 4.8) * 0.44 + exp(-rSun * 1.8) * 0.18;
                float spokeA = pow(0.5 + 0.5 * cos(ang * 10.0 + 0.35 + sin(t * 0.15) * 0.05), 4.0);
                float spokeB = pow(0.5 + 0.5 * cos(ang * 6.0 - 0.85), 6.0);
                float sunRays = (spokeA * 0.24 + spokeB * 0.20) * exp(-rSun * 7.5) * smoothstep(0.012, 0.055, rSun);
                float3 sunTint = lerp(float3(1.00, 0.74, 0.36), AccentColor.rgb, 0.14);
                skyCol += sunTint * (corona + sunRays) * Intensity;
                skyCol += float3(1.65, 1.56, 1.38) * sunCore * Intensity;

                // Gliding seabirds in distant golden sky
                if (uv.y < horizon - 0.03) {
                    [unroll]
                    for (int b = 0; b < 3; b++) {
                        float bx = frac(0.18 + b * 0.27 + t * (0.012 + b * 0.004)) * 1.2 - 0.1;
                        float by = horizon - 0.14 - b * 0.045 + sin(t * 1.1 + b * 2.1) * 0.012;
                        float2 bp = (uv - float2(bx, by)) * float2(aspect, 1.0);
                        float wing = sin(t * 6.5 + b * 1.7) * 0.004;
                        float bd = min(
                            sdSeg2(bp, float2(0.0, 0.0), float2(-0.011, -0.004 + wing)),
                            sdSeg2(bp, float2(0.0, 0.0), float2( 0.011, -0.004 + wing)));
                        skyCol = lerp(skyCol, float3(0.12, 0.09, 0.10), smoothstep(0.0018, 0.0005, bd));
                    }
                }

                float3 col = skyCol;
                float shipTravel = t * 2.15;

                // Distant coastal leftPeak & right headland silhouettes on the horizon
                float mxL = uv.x + par.x * 0.85;
                float leftPeak = horizon + 0.006 - 0.036 * exp(-pow((mxL - 0.12) / 0.11, 2.0)) - 0.015 * exp(-pow((mxL - 0.24) / 0.06, 2.0));
                leftPeak -= (smoothValNoise(float2(mxL * 24.0, 3.1)) - 0.5) * 0.008;
                float rightPeak = horizon + 0.006 - 0.028 * exp(-pow((mxL - 0.89) / 0.10, 2.0));
                rightPeak -= (smoothValNoise(float2(mxL * 26.0, 8.7)) - 0.5) * 0.006;
                float farLandY = min(leftPeak, rightPeak);
                if (uv.y < horizon + 0.005 && uv.y > farLandY) {
                    col = lerp(col, lerp(float3(0.16, 0.15, 0.19), horizonGold * 0.45, 0.35), smoothstep(farLandY - 0.002, farLandY + 0.003, uv.y) * 0.85);
                }

                // Ocean sea surface + random coral reefs, islands, and leaping dolphins
                if (uv.y >= horizon) {
                    float depth = max(uv.y - horizon, 0.002);
                    float z = 0.40 / depth;
                    float wx = (uv.x - 0.5 + par.x * 1.1) * aspect * z;
                    float wz = z + shipTravel;

                    float2 wp = float2(wx * 0.95, wz * 1.15);
                    float hC = oceanWaveH(wp, t);
                    float eps = 0.085;
                    float hZ = oceanWaveH(wp + float2(0.0, eps), t);
                    float hX = oceanWaveH(wp + float2(eps, 0.0), t);

                    float3 waveN = normalize(float3((hC - hX) * 1.6, 1.0, (hC - hZ) * 2.2));
                    float3 viewDir = normalize(float3(-(uv.x - 0.5) * aspect, 0.34 + depth, -1.0));
                    float fresnel = pow(1.0 - saturate(dot(waveN, float3(0.0, 1.0, 0.0))), 2.2);

                    float3 deepWater = float3(0.025, 0.105, 0.175);
                    float3 midWater = float3(0.055, 0.245, 0.345);
                    float3 seaCol = lerp(deepWater, midWater, saturate(hC + 0.45));
                    seaCol = lerp(seaCol, lerp(horizonGold, upperSlate, 0.35) * 0.55, fresnel * 0.55);

                    // Random passing ocean encounters along left & right voyage lanes
                    float cellLen = 11.5;
                    float slot = floor(wz / cellLen);
                    float localZ = (wz - slot * cellLen) / cellLen;

                    [unroll]
                    for (int side = -1; side <= 1; side += 2) {
                        float fs = (float)side;
                        float rKind = hash21(float2(slot * 1.7, fs * 13.3 + 5.1));
                        float rLat = hash21(float2(slot * 3.1, fs * 7.9 + 2.4));
                        float laneX = fs * (1.85 + rLat * 2.45);
                        float laneZ = 0.50;
                        float2 rel = float2(wx - laneX, (localZ - laneZ) * cellLen * 0.45);
                        float dEnc = length(rel);

                        if (rKind < 0.34) {
                            // Submerged coral reef patch with turquoise lagoon & colorful coral blooms
                            float reefNoise = cloudOceanFbm(float2(wx * 1.7 + slot, wz * 1.7));
                            float reefRad = 1.45 + 0.65 * reefNoise;
                            float shallow = smoothstep(reefRad, reefRad * 0.28, dEnc) * smoothstep(0.04, 0.24, depth);
                            if (shallow > 0.01) {
                                float3 lagoonCol = lerp(float3(0.05, 0.52, 0.58), float3(0.16, 0.80, 0.76), shallow);
                                float coralSpots = smoothstep(0.56, 0.82, smoothValNoise(float2(wx * 4.5 + slot, wz * 4.5)));
                                float3 coralHue = lerp(float3(0.96, 0.42, 0.48), float3(0.98, 0.68, 0.28), hash21(float2(floor(wx * 3.0), floor(wz * 3.0))));
                                float caustic = pow(0.5 + 0.5 * sin(wx * 7.0 + wz * 6.0 - t * 3.5), 3.0) * 0.22;
                                seaCol = lerp(seaCol, lagoonCol + coralHue * coralSpots * 0.55 + caustic, shallow * 0.78);
                            }
                        } else if (rKind < 0.66) {
                            // Tropical island mound + sandy shoreline + palm tree silhouettes
                            float islR = 1.25 + rLat * 0.55;
                            float shoal = smoothstep(islR + 0.9, islR, dEnc);
                            seaCol = lerp(seaCol, float3(0.12, 0.64, 0.62), shoal * 0.48);

                            float mound = smoothstep(islR, islR * 0.15, dEnc);
                            if (mound > 0.01) {
                                float beachRim = smoothstep(0.01, 0.22, mound) * (1.0 - smoothstep(0.22, 0.45, mound));
                                float3 islCol = lerp(float3(0.84, 0.68, 0.44), float3(0.04, 0.10, 0.07), smoothstep(0.16, 0.42, mound));
                                islCol += float3(0.55, 0.34, 0.14) * beachRim * 0.55;
                                seaCol = lerp(seaCol, islCol, smoothstep(0.01, 0.16, mound));
                            }

                            // Two curved palm silhouettes perched on the island crest
                            float2 islScreen = float2(0.5 + (laneX / max(z * aspect, 0.1)) - par.x * 1.1, horizon + 0.40 / max(slot * cellLen + laneZ * cellLen - shipTravel, 0.5));
                            float palmScale = clamp(0.14 / max(z, 0.4), 0.012, 0.055);
                            if (localZ > 0.36 && localZ < 0.64 && abs(wx - laneX) < 1.1) {
                                float2 pp = (uv - islScreen) * float2(aspect, 1.0);
                                float trunk = sdSeg2(pp, float2(0.0, 0.0), float2(palmScale * 0.25, -palmScale));
                                float frond1 = sdSeg2(pp, float2(palmScale * 0.25, -palmScale), float2(-palmScale * 0.45, -palmScale * 0.85));
                                float frond2 = sdSeg2(pp, float2(palmScale * 0.25, -palmScale), float2( palmScale * 0.85, -palmScale * 0.82));
                                float frond3 = sdSeg2(pp, float2(palmScale * 0.25, -palmScale), float2( palmScale * 0.22, -palmScale * 1.28));
                                float pMask = smoothstep(palmScale * 0.14, palmScale * 0.04, min(min(trunk, frond1), min(frond2, frond3)));
                                seaCol = lerp(seaCol, float3(0.03, 0.05, 0.04), pMask * 0.92);
                            }
                        } else {
                            // Leaping dolphin splash rings & glistening dorsal arcs
                            float splash = exp(-abs(dEnc - frac(t * 0.85 + rLat) * 0.95) * 14.0) * (1.0 - frac(t * 0.85 + rLat));
                            seaCol += float3(0.88, 0.95, 1.0) * splash * 0.55;
                        }
                    }

                    // Golden sun reflection column & wave glints on the ocean
                    float sunAxisX = (uv.x - sunPos.x) * aspect;
                    float sunSpread = 0.045 + depth * 0.22;
                    float sunPath = exp(-pow(sunAxisX / sunSpread, 2.0));
                    float glint = pow(saturate(dot(reflect(-viewDir, waveN), normalize(float3(sunPos.x - 0.5, 0.22, 1.0)))), 18.0);
                    float crestFoam = smoothstep(0.30, 0.56, hC) * smoothstep(0.02, 0.24, depth);

                    seaCol += lerp(float3(1.0, 0.72, 0.34), AccentColor.rgb, 0.10) * (sunPath * 0.42 + glint * (0.45 + sunPath * 1.25)) * Intensity;
                    seaCol += float3(0.78, 0.88, 0.95) * crestFoam * 0.16;

                    // Bow spray V-foam parting outward from the ship's bow nose
                    float bowTipY = 0.715 + sin(t * 1.85) * 0.008;
                    if (uv.y > bowTipY - 0.02) {
                        float dyBow = max(0.0, uv.y - bowTipY);
                        float dxBow = abs(uv.x - 0.5) * aspect;
                        float hullHalf = 0.02 + dyBow * 0.88;
                        float sprayDist = abs(dxBow - hullHalf);
                        float sprayFoam = exp(-sprayDist * 65.0) * (0.55 + 0.45 * smoothValNoise(float2(dxBow * 28.0, wz * 3.5)));
                        seaCol = lerp(seaCol, float3(0.92, 0.96, 0.98), saturate(sprayFoam) * 0.78);
                    }

                    float horizonHaze = exp(-depth * 14.0);
                    float3 horizonMist = lerp(float3(0.99, 0.72, 0.38), float3(1.00, 0.86, 0.60), sunPath);
                    col = lerp(seaCol, horizonMist, horizonHaze);
                    col = lerp(col, skyCol, exp(-depth * 48.0) * 0.55);

                    // Screen-space leaping dolphins arcing above the waves in mid-distance
                    [unroll]
                    for (int dIdx = 0; dIdx < 2; dIdx++) {
                        float cycle = frac(t * 0.24 + dIdx * 0.47);
                        if (cycle < 0.62) {
                            float jumpP = cycle / 0.62;
                            float sideS = (dIdx == 0) ? -1.0 : 1.0;
                            float baseDx = sideS * (0.14 + 0.09 * dIdx) - jumpP * sideS * 0.08;
                            float baseDy = horizon + 0.14 + dIdx * 0.045;
                            float arcY = sin(jumpP * 3.14159) * 0.068;
                            float2 dpPos = float2(0.5 + baseDx - par.x * 0.6, baseDy - arcY);
                            float2 dp = (uv - dpPos) * float2(aspect, 1.0);
                            float pitchAng = (0.5 - jumpP) * 1.45 * sideS;
                            float cd = cos(pitchAng), sdA = sin(pitchAng);
                            dp = float2(dp.x * cd - dp.y * sdA, dp.x * sdA + dp.y * cd);
                            float body = length(float2(dp.x * 0.42, dp.y * 1.65 - abs(dp.x) * 0.22)) - 0.013;
                            float fin = sdSeg2(dp, float2(0.0, -0.005), float2(-0.006 * sideS, -0.022)) - 0.0025;
                            float dDolphin = min(body, fin);
                            if (dDolphin < 0.004) {
                                float dolMask = smoothstep(0.003, 0.0005, dDolphin);
                                float dolRim = exp(-abs(dDolphin) * 280.0);
                                float3 dolCol = float3(0.09, 0.15, 0.22) + float3(0.85, 0.62, 0.36) * dolRim;
                                col = lerp(col, dolCol, dolMask);
                            }
                        }
                    }
                }

                // First-person ship bow foredeck + stainless steel pulpit & handrails (bottom foreground)
                float shipBob = sin(t * 1.85) * 0.009;
                float shipRoll = cos(t * 1.35) * 0.028;
                float2 bp = float2((uv.x - 0.5) * aspect, uv.y - (0.725 + shipBob));
                float cr = cos(shipRoll), sr = sin(shipRoll);
                bp = float2(bp.x * cr - bp.y * sr, bp.x * sr + bp.y * cr);

                if (bp.y > -0.075) {
                    // Pointed foredeck silhouette expanding smoothly from bow tip (0, 0) down to bottom corners
                    float bowHalf = max(0.0, bp.y * 0.94 + 0.018 * sqrt(max(0.0, bp.y + 0.005)));
                    float inHull = smoothstep(bowHalf + 0.005, bowHalf - 0.005, abs(bp.x)) * step(0.0, bp.y);
                    if (inHull > 0.01) {
                        float edgeBand = smoothstep(bowHalf - 0.036, bowHalf - 0.005, abs(bp.x));
                        float plankLine = smoothstep(0.04, 0.0, abs(frac(bp.x * 26.0) - 0.5));
                        float3 teakDeck = lerp(float3(0.11, 0.08, 0.06), float3(0.18, 0.13, 0.09), 1.0 - plankLine * 0.4);
                        teakDeck += float3(0.42, 0.24, 0.10) * exp(-bp.y * 7.0) * 0.45;
                        float3 gunwale = lerp(float3(0.58, 0.62, 0.68), float3(0.95, 0.78, 0.56), exp(-bp.y * 5.0) * 0.55);
                        float3 deckCol = lerp(teakDeck, gunwale, edgeBand);
                        col = lerp(col, deckCol, inHull);
                    }

                    // Bow pulpit & twin stainless steel safety railings on port and starboard
                    float railD = 10.0;
                    float2 tipTop = float2(0.0, -0.056);
                    float2 midL = float2(-0.145, 0.055), midR = float2(0.145, 0.055);
                    float2 aftL = float2(-0.34, 0.24), aftR = float2(0.34, 0.24);
                    railD = min(railD, sdSeg2(bp, tipTop, midL));
                    railD = min(railD, sdSeg2(bp, tipTop, midR));
                    railD = min(railD, sdSeg2(bp, midL, aftL));
                    railD = min(railD, sdSeg2(bp, midR, aftR));
                    // Lower rail & stanchion posts
                    railD = min(railD, sdSeg2(bp, float2(0.0, -0.025), midL + float2(0.0, 0.032)));
                    railD = min(railD, sdSeg2(bp, float2(0.0, -0.025), midR + float2(0.0, 0.032)));
                    railD = min(railD, sdSeg2(bp, midL + float2(0.0, 0.032), aftL + float2(0.0, 0.038)));
                    railD = min(railD, sdSeg2(bp, midR + float2(0.0, 0.032), aftR + float2(0.0, 0.038)));
                    railD = min(railD, sdSeg2(bp, float2(0.0, 0.005), tipTop));
                    railD = min(railD, sdSeg2(bp, midL, float2(-0.140, 0.125)));
                    railD = min(railD, sdSeg2(bp, midR, float2( 0.140, 0.125)));
                    railD = min(railD, sdSeg2(bp, aftL, float2(-0.295, 0.305)));
                    railD = min(railD, sdSeg2(bp, aftR, float2( 0.295, 0.305)));

                    float railMask = smoothstep(0.0055, 0.0018, railD);
                    float3 railCol = lerp(float3(0.45, 0.50, 0.56), float3(1.0, 0.84, 0.58), 0.45);
                    col = lerp(col, railCol, railMask);
                }

                // Subtle diagonal sun lens-flare & bokeh discs
                float2 flareAxis = float2(0.055 * aspect, 0.62);
                float2 flareDir = normalize(flareAxis);
                float along = dot(sd, flareDir);
                float perp = length(sd - flareDir * along);
                float shaft = exp(-perp * 38.0) * smoothstep(0.02, 0.18, along) * smoothstep(0.85, 0.08, along);
                col += float3(1.0, 0.52, 0.22) * shaft * 0.20 * Intensity;

                if (CursorReactive > 0.5 && ClickAge < 2.2) {
                    float dClick = length((uv - Mouse.zw) * float2(aspect, 1.0));
                    float ring = exp(-abs(dClick - ClickAge * 0.55) * 35.0) * exp(-ClickAge * 2.5);
                    col += lerp(float3(1.0, 0.80, 0.35), AccentColor.rgb, 0.25) * ring * 0.65 * Intensity;
                }

                col = col / (1.0 + col * 0.16);
                return float4(saturate(col), 1.0);
            }
            """,

        ["minimal_clock_grid"] = CommonHeader + """
            float sdSeg(float2 p, float2 a, float2 b) {
                float2 pa = p - a, ba = b - a;
                float h = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-6), 0.0, 1.0);
                return length(pa - ba * h);
            }

            float clockNoise(float2 p) {
                float2 i = floor(p) + float2(19.3, 47.7);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float clockFbm(float2 p) {
                float v = 0.0;
                float a = 0.52;
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
                [unroll]
                for (int i = 0; i < 4; i++) {
                    v += a * clockNoise(p);
                    p = mul(rot, p) * 2.04 + float2(13.1, 29.7);
                    a *= 0.48;
                }
                return v;
            }

            uint sg(uint ax, uint ay, uint bx, uint by) {
                return 1u + (ax * 5u + ay) + 25u * (bx * 5u + by);
            }

            uint p3(uint s0, uint s1, uint s2) {
                return s0 | (s1 << 10) | (s2 << 20);
            }

            uint4 glyphData(int ch, bool hero) {
                switch (ch) {
                    case 0: return uint4(p3(sg(1,0,3,0), sg(3,0,4,1), sg(4,1,4,3)), p3(sg(4,3,3,4), sg(3,4,1,4), sg(1,4,0,3)), p3(sg(0,3,0,1), sg(0,1,1,0), 0u), 0u);
                    case 1: return uint4(p3(sg(1,1,2,0), sg(2,0,2,4), sg(1,4,3,4)), 0u, 0u, 0u);
                    case 2: return uint4(p3(sg(0,1,1,0), sg(1,0,3,0), sg(3,0,4,1)), p3(sg(4,1,0,4), sg(0,4,4,4), 0u), 0u, 0u);
                    case 3: return uint4(p3(sg(0,0,3,0), sg(3,0,4,1), sg(4,1,3,2)), p3(sg(1,2,3,2), sg(3,2,4,3), sg(4,3,3,4)), p3(sg(3,4,0,4), 0u, 0u), 0u);
                    case 4: return uint4(p3(sg(3,4,3,0), sg(3,0,0,3), sg(0,3,4,3)), 0u, 0u, 0u);
                    case 5: return uint4(p3(sg(4,0,0,0), sg(0,0,0,2), sg(0,2,3,2)), p3(sg(3,2,4,3), sg(4,3,3,4), sg(3,4,0,4)), 0u, 0u);
                    case 6: return uint4(p3(sg(3,0,1,0), sg(1,0,0,1), sg(0,1,0,3)), p3(sg(0,3,1,4), sg(1,4,3,4), sg(3,4,4,3)), p3(sg(4,3,3,2), sg(3,2,0,2), 0u), 0u);
                    case 7: return uint4(p3(sg(0,0,4,0), sg(4,0,1,4), 0u), 0u, 0u, 0u);
                    case 8: return uint4(p3(sg(1,0,3,0), sg(3,0,4,1), sg(4,1,3,2)), p3(sg(1,2,3,2), sg(1,2,0,1), sg(0,1,1,0)), p3(sg(1,2,0,3), sg(0,3,1,4), sg(1,4,3,4)), p3(sg(3,4,4,3), sg(4,3,3,2), 0u));
                    case 9: return uint4(p3(sg(4,1,3,0), sg(3,0,1,0), sg(1,0,0,1)), p3(sg(0,1,1,2), sg(1,2,4,2), sg(4,1,4,3)), p3(sg(4,3,3,4), sg(3,4,1,4), sg(1,4,0,3)), 0u);
                    case 10: return hero
                        ? uint4(p3(sg(0,4,2,0), sg(2,0,4,4), 0u), 0u, 0u, 0u)
                        : uint4(p3(sg(0,4,2,0), sg(2,0,4,4), sg(1,3,3,3)), 0u, 0u, 0u);
                    case 11: return uint4(p3(sg(0,0,0,4), sg(0,0,3,0), sg(3,0,4,1)), p3(sg(4,1,3,2), sg(0,2,3,2), sg(3,2,4,3)), p3(sg(4,3,3,4), sg(3,4,0,4), 0u), 0u);
                    case 12: return uint4(p3(sg(4,1,3,0), sg(3,0,1,0), sg(1,0,0,1)), p3(sg(0,1,0,3), sg(0,3,1,4), sg(1,4,3,4)), p3(sg(3,4,4,3), 0u, 0u), 0u);
                    case 13: return uint4(p3(sg(0,0,0,4), sg(0,0,3,0), sg(3,0,4,1)), p3(sg(4,1,4,3), sg(4,3,3,4), sg(3,4,0,4)), 0u, 0u);
                    case 14: return uint4(p3(sg(4,0,0,0), sg(0,0,0,4), sg(0,4,4,4)), p3(sg(0,2,3,2), 0u, 0u), 0u, 0u);
                    case 15: return uint4(p3(sg(4,0,0,0), sg(0,0,0,4), sg(0,2,3,2)), 0u, 0u, 0u);
                    case 16: return uint4(p3(sg(4,1,3,0), sg(3,0,1,0), sg(1,0,0,1)), p3(sg(0,1,0,3), sg(0,3,1,4), sg(1,4,3,4)), p3(sg(3,4,4,3), sg(4,3,4,2), sg(4,2,2,2)), 0u);
                    case 17: return hero
                        ? uint4(p3(sg(0,0,0,4), sg(4,0,4,4), sg(1,2,3,2)), 0u, 0u, 0u)
                        : uint4(p3(sg(0,0,0,4), sg(4,0,4,4), sg(0,2,4,2)), 0u, 0u, 0u);
                    case 18: return uint4(p3(sg(1,0,3,0), sg(2,0,2,4), sg(1,4,3,4)), 0u, 0u, 0u);
                    case 19: return uint4(p3(sg(1,0,4,0), sg(4,0,4,3), sg(4,3,3,4)), p3(sg(3,4,1,4), sg(1,4,0,3), 0u), 0u, 0u);
                    case 21: return uint4(p3(sg(0,0,0,4), sg(0,4,4,4), 0u), 0u, 0u, 0u);
                    case 22: return uint4(p3(sg(0,4,0,0), sg(0,0,2,2), sg(2,2,4,0)), p3(sg(4,0,4,4), 0u, 0u), 0u, 0u);
                    case 23: return uint4(p3(sg(0,4,0,0), sg(0,0,4,4), sg(4,4,4,0)), 0u, 0u, 0u);
                    case 24: return uint4(p3(sg(1,0,3,0), sg(3,0,4,1), sg(4,1,4,3)), p3(sg(4,3,3,4), sg(3,4,1,4), sg(1,4,0,3)), p3(sg(0,3,0,1), sg(0,1,1,0), 0u), 0u);
                    case 25: return uint4(p3(sg(0,4,0,0), sg(0,0,3,0), sg(3,0,4,1)), p3(sg(4,1,3,2), sg(3,2,0,2), 0u), 0u, 0u);
                    case 27: return uint4(p3(sg(0,4,0,0), sg(0,0,3,0), sg(3,0,4,1)), p3(sg(4,1,3,2), sg(3,2,0,2), sg(2,2,4,4)), 0u, 0u);
                    case 28: return uint4(p3(sg(4,1,3,0), sg(3,0,1,0), sg(1,0,0,1)), p3(sg(0,1,1,2), sg(1,2,3,2), sg(3,2,4,3)), p3(sg(4,3,3,4), sg(3,4,1,4), sg(1,4,0,3)), 0u);
                    case 29: return hero
                        ? uint4(p3(sg(0,0,4,0), sg(2,1,2,4), 0u), 0u, 0u, 0u)
                        : uint4(p3(sg(0,0,4,0), sg(2,0,2,4), 0u), 0u, 0u, 0u);
                    case 30: return uint4(p3(sg(0,0,0,3), sg(0,3,1,4), sg(1,4,3,4)), p3(sg(3,4,4,3), sg(4,3,4,0), 0u), 0u, 0u);
                    case 31: return uint4(p3(sg(0,0,2,4), sg(2,4,4,0), 0u), 0u, 0u, 0u);
                    case 32: return uint4(p3(sg(0,0,1,4), sg(1,4,2,2), sg(2,2,3,4)), p3(sg(3,4,4,0), 0u, 0u), 0u, 0u);
                    case 34: return uint4(p3(sg(0,0,2,2), sg(4,0,2,2), sg(2,2,2,4)), 0u, 0u, 0u);
                    case 36: return uint4(p3(sg(2,3,2,4), sg(2,4,1,4), 0u), 0u, 0u, 0u);
                    default: return uint4(0u, 0u, 0u, 0u);
                }
            }

            float sampleGlyph(float2 p, int ch, float stroke, bool hero) {
                if (ch == 38 || abs(p.x) > 0.65 || abs(p.y) > 0.95)
                    return 0.0;
                if (ch == 37) {
                    float dDot = min(length(p - float2(0.0, -0.26)), length(p - float2(0.0, 0.26)));
                    return smoothstep(stroke * 1.45, stroke * 0.55, dDot);
                }

                uint4 data = glyphData(ch, hero);
                uint words[4] = { data.x, data.y, data.z, data.w };
                float d = 1e5;
                [unroll]
                for (int w = 0; w < 4; w++) {
                    uint word = words[w];
                    [unroll]
                    for (int k = 0; k < 3; k++) {
                        uint code = (word >> (k * 10)) & 1023u;
                        if (code != 0u) {
                            uint c = code - 1u;
                            uint a = c % 25u;
                            uint b = c / 25u;
                            float2 pA = float2(((float)(a / 5u) - 2.0) * 0.21, ((float)(a % 5u) - 2.0) * 0.36);
                            float2 pB = float2(((float)(b / 5u) - 2.0) * 0.21, ((float)(b % 5u) - 2.0) * 0.36);
                            d = min(d, sdSeg(p, pA, pB));
                        }
                    }
                }
                return smoothstep(stroke + 0.04, max(stroke - 0.04, 0.01), d);
            }

            float pineBough(float2 uv, float2 center, float rx, float ry, float grain) {
                float2 q = (uv - center) / float2(rx, ry);
                float d = length(q) + (grain - 0.5) * 0.58 + 0.06 * sin(uv.x * 220.0);
                return smoothstep(0.95, 0.72, d);
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;
                float t = Time * Speed;
                float2 par = CursorReactive > 0.5 ? (Mouse.xy - 0.5) * float2(0.018, 0.010) : float2(0.0, 0.0);
                float2 cursor = Mouse.xy;

                float skyDark = smoothstep(0.0, 0.44, uv.y);
                float colVal = lerp(0.028, 0.145, skyDark);
                float valleyMist = exp(-pow((uv.y - 0.50) / 0.20, 2.0)) * exp(-pow((uv.x - 0.48) / 0.48, 2.0));
                float mistClouds = clockFbm(float2(uv.x * 3.2 - t * 0.025, uv.y * 4.4));
                colVal += valleyMist * (0.34 + mistClouds * 0.44);

                float fx = uv.x + par.x * 0.35;
                float farRidge = 0.58
                    - 0.11 * exp(-pow((fx - 0.31) / 0.14, 2.0))
                    - 0.08 * exp(-pow((fx - 0.69) / 0.15, 2.0))
                    - 0.05 * exp(-pow((fx - 0.53) / 0.11, 2.0))
                    + (clockFbm(float2(fx * 11.0, 2.1)) - 0.5) * 0.065;
                if (uv.y > farRidge) {
                    float depthFog = exp(-(uv.y - farRidge) * 8.0);
                    float farShade = lerp(0.24, 0.42, mistClouds) * (1.0 - depthFog * 0.35) + valleyMist * depthFog * 0.30;
                    colVal = lerp(colVal, farShade, smoothstep(farRidge, farRidge + 0.008, uv.y));
                }

                float mx = uv.x + par.x * 0.65;
                float midRight = 0.72
                    - 0.26 * exp(-pow((mx - 0.92) / 0.16, 2.0))
                    - 0.14 * exp(-pow((mx - 0.74) / 0.10, 2.0))
                    + (clockFbm(float2(mx * 16.0, 5.7)) - 0.5) * 0.065;
                float midLeft = 0.76 - 0.14 * exp(-pow((mx - 0.08) / 0.15, 2.0)) + (clockFbm(float2(mx * 14.0, 8.2)) - 0.5) * 0.05;
                float midY = min(midRight, midLeft);
                if (uv.y > midY) {
                    float wisp = clockFbm(float2(uv.x * 5.2 - t * 0.032, uv.y * 7.5)) * smoothstep(midY, midY + 0.20, uv.y);
                    float midShade = lerp(0.055, 0.22, wisp * 0.65);
                    colVal = lerp(colVal, midShade, smoothstep(midY, midY + 0.006, uv.y));
                }

                float snowAccum = 0.0;
                [unroll]
                for (int layer = 0; layer < 2; layer++) {
                    float scale = (layer == 0) ? 20.0 : 12.0;
                    float2 windShift = float2(-t * (0.016 + layer * 0.010), -t * (0.028 + layer * 0.018));
                    if (CursorReactive > 0.5) {
                        float dc = length((uv - cursor) * float2(aspect, 1.0));
                        windShift += normalize(uv - cursor + 1e-4) * exp(-dc * 6.5) * 0.035;
                    }
                    float2 suv = (uv + windShift) * float2(aspect * scale, scale);
                    float2 sid = floor(suv);
                    float2 sgv = frac(suv) - 0.5;
                    float sr = hash21(sid + layer * 37.3);
                    if (sr > 0.87) {
                        float2 jitter = (float2(hash21(sid + 3.1), hash21(sid + 9.7)) - 0.5) * 0.65;
                        jitter.x += sin(t * 1.4 + sr * 25.0) * 0.08;
                        float dFlake = length(sgv - jitter);
                        float rad = lerp(0.04, 0.14, hash21(sid + 17.5));
                        float alpha = (layer == 0) ? 0.55 : 0.35;
                        snowAccum += smoothstep(rad, rad * 0.2, dFlake) * alpha;
                    }
                }
                colVal += snowAccum * 0.55;

                float px = uv.x + par.x * 1.0;
                float py = uv.y + par.y * 0.6;
                float sway = sin(t * 0.85 + py * 3.5) * 0.0022 * smoothstep(0.95, 0.45, py);
                float2 pUv = float2(px + sway, py);
                float pineGrain = clockFbm(pUv * float2(78.0, 128.0));

                float dTrunk = min(
                    sdSeg(pUv * float2(aspect, 1.0), float2(0.115 * aspect, 0.96), float2(0.138 * aspect, 0.68)),
                    sdSeg(pUv * float2(aspect, 1.0), float2(0.138 * aspect, 0.68), float2(0.128 * aspect, 0.46)));
                dTrunk = min(dTrunk, sdSeg(pUv * float2(aspect, 1.0), float2(0.134 * aspect, 0.61), float2(0.045 * aspect, 0.56)));
                dTrunk = min(dTrunk, sdSeg(pUv * float2(aspect, 1.0), float2(0.131 * aspect, 0.55), float2(0.210 * aspect, 0.52)));
                dTrunk = min(dTrunk, sdSeg(pUv * float2(aspect, 1.0), float2(0.129 * aspect, 0.49), float2(0.068 * aspect, 0.45)));

                float pineMask = smoothstep(0.008, 0.003, dTrunk);
                pineMask = max(pineMask, pineBough(pUv, float2(0.125, 0.455), 0.075, 0.032, pineGrain));
                pineMask = max(pineMask, pineBough(pUv, float2(0.068, 0.505), 0.068, 0.028, pineGrain));
                pineMask = max(pineMask, pineBough(pUv, float2(0.185, 0.525), 0.062, 0.024, pineGrain));
                pineMask = max(pineMask, pineBough(pUv, float2(0.055, 0.580), 0.065, 0.028, pineGrain));
                pineMask = max(pineMask, pineBough(pUv, float2(0.165, 0.615), 0.052, 0.022, pineGrain));
                pineMask = max(pineMask, pineBough(pUv, float2(0.222, 0.725), 0.058, 0.028, pineGrain));
                colVal = lerp(colVal, 0.015, pineMask);

                float rx = uv.x + par.x * 1.15;
                float rockPeak = 1.08
                    - 0.495 * exp(-pow((rx - 0.465) / 0.16, 2.0))
                    - 0.16 * exp(-pow((rx - 0.33) / 0.10, 2.0))
                    - 0.15 * exp(-pow((rx - 0.60) / 0.10, 2.0))
                    - 0.28 * exp(-pow((rx - 0.04) / 0.18, 2.0));
                rockPeak += (clockFbm(float2(rx * 22.0, 4.3)) - 0.5) * 0.045;
                rockPeak += (clockFbm(float2(rx * 55.0, 9.1)) - 0.5) * 0.015;
                rockPeak = lerp(rockPeak, 0.592, exp(-pow((rx - 0.465) / 0.042, 2.0)) * 0.94);
                rockPeak += par.y * 0.85;

                float rockMask = smoothstep(rockPeak - 0.0025, rockPeak + 0.003, uv.y);
                float rockEdge = exp(-abs(uv.y - rockPeak) * 140.0);
                float rockShade = 0.012 + rockEdge * 0.065;
                colVal = lerp(colVal, rockShade, rockMask);

                float2 samBase = float2(0.465 - par.x * 1.15, 0.592 + par.y * 0.85);
                float2 sp = (uv - samBase) * float2(aspect, 1.0);
                float samD = 1e5;
                samD = min(samD, sdSeg(sp, float2(-0.007, -0.040), float2(-0.012, 0.002)) - 0.0045);
                samD = min(samD, sdSeg(sp, float2( 0.006, -0.040), float2( 0.011, 0.002)) - 0.0045);
                samD = min(samD, sdSeg(sp, float2(-0.001, -0.084), float2(-0.001, -0.042)) - 0.013);
                samD = min(samD, sdSeg(sp, float2(-0.014, -0.072), float2( 0.013, -0.072)) - 0.0065);
                samD = min(samD, sdSeg(sp, float2(0.0, -0.098), float2(0.0, -0.086)) - 0.006);
                float2 hp = sp - float2(0.0, -0.100);
                if (hp.y >= -0.018 && hp.y <= 0.003) {
                    float halfW = (hp.y + 0.018) * 1.85;
                    samD = min(samD, abs(hp.x) - halfW);
                }
                float sashWave = sin(t * 3.2) * 0.0035;
                samD = min(samD, sdSeg(sp, float2(0.008, -0.093), float2(0.036, -0.088 + sashWave)) - 0.0020);
                samD = min(samD, sdSeg(sp, float2(0.036, -0.088 + sashWave), float2(0.056, -0.081 + sashWave * 1.5)) - 0.0014);
                samD = min(samD, sdSeg(sp, float2(-0.014, -0.058), float2(-0.044, 0.006)) - 0.0016);
                samD = min(samD, sdSeg(sp, float2(0.007, -0.046), float2(0.042, -0.025)) - 0.0020);

                float samMask = smoothstep(0.0022, 0.0005, samD);
                colVal = lerp(colVal, 0.010, samMask);

                colVal += snowAccum * 0.42;

                int dow = clamp((int)round(DateParams.x), 0, 6);
                int day = clamp((int)round(DateParams.y), 1, 31);
                int month = clamp((int)round(DateParams.z), 1, 12);
                int year = clamp((int)round(DateParams.w), 0, 9999);
                int hh = clamp((int)CustomParams.x, 0, 23);
                int mm = clamp((int)CustomParams.y, 0, 59);

                int weekdays[7][9] = {
                    { 28, 30, 23, 13, 10, 34, 38, 38, 38 },
                    { 22, 24, 23, 13, 10, 34, 38, 38, 38 },
                    { 29, 30, 14, 28, 13, 10, 34, 38, 38 },
                    { 32, 14, 13, 23, 14, 28, 13, 10, 34 },
                    { 29, 17, 30, 27, 28, 13, 10, 34, 38 },
                    { 15, 27, 18, 13, 10, 34, 38, 38, 38 },
                    { 28, 10, 29, 30, 27, 13, 10, 34, 38 }
                };
                int weekLens[7] = { 6, 6, 7, 9, 8, 6, 8 };

                int months[12][9] = {
                    { 19, 10, 23, 30, 10, 27, 34, 38, 38 },
                    { 15, 14, 11, 27, 30, 10, 27, 34, 38 },
                    { 22, 10, 27, 12, 17, 38, 38, 38, 38 },
                    { 10, 25, 27, 18, 21, 38, 38, 38, 38 },
                    { 22, 10, 34, 38, 38, 38, 38, 38, 38 },
                    { 19, 30, 23, 14, 38, 38, 38, 38, 38 },
                    { 19, 30, 21, 34, 38, 38, 38, 38, 38 },
                    { 10, 30, 16, 30, 28, 29, 38, 38, 38 },
                    { 28, 14, 25, 29, 14, 22, 11, 14, 27 },
                    { 24, 12, 29, 24, 11, 14, 27, 38, 38 },
                    { 23, 24, 31, 14, 22, 11, 14, 27, 38 },
                    { 13, 14, 12, 14, 22, 11, 14, 27, 38 }
                };
                int monthLens[12] = { 7, 8, 5, 5, 3, 4, 4, 6, 9, 7, 8, 8 };

                float textMask = 0.0;
                float2 pBase = float2((uv.x - 0.5) * aspect, uv.y);

                int wLen = weekLens[dow];
                float wStep = 0.068;
                float wScale = 0.026;
                float wStart = -0.5 * (float)(wLen - 1) * wStep;
                if (abs(pBase.y - 0.168) < 0.036) {
                    int wi = (int)floor((pBase.x - wStart) / wStep + 0.5);
                    if (wi >= 0 && wi < wLen) {
                        float2 gp = (pBase - float2(wStart + wi * wStep, 0.168)) / wScale;
                        textMask = max(textMask, sampleGlyph(gp, weekdays[dow][wi], 0.095, true));
                    }
                }

                int mIdx = month - 1;
                int mLen = monthLens[mIdx];
                int dLen = 2 + 1 + mLen + 2 + 4;
                float dStep = 0.0155;
                float dScale = 0.0105;
                float dStart = -0.5 * (float)(dLen - 1) * dStep;
                if (abs(pBase.y - 0.232) < 0.016) {
                    int di = (int)floor((pBase.x - dStart) / dStep + 0.5);
                    if (di >= 0 && di < dLen) {
                        int ch = 38;
                        if (di == 0) ch = day / 10;
                        else if (di == 1) ch = day % 10;
                        else if (di >= 3 && di < 3 + mLen) ch = months[mIdx][di - 3];
                        else if (di == 3 + mLen) ch = 36;
                        else if (di == dLen - 4) ch = (year / 1000) % 10;
                        else if (di == dLen - 3) ch = (year / 100) % 10;
                        else if (di == dLen - 2) ch = (year / 10) % 10;
                        else if (di == dLen - 1) ch = year % 10;
                        float2 gp = (pBase - float2(dStart + di * dStep, 0.232)) / dScale;
                        textMask = max(textMask, sampleGlyph(gp, ch, 0.11, false));
                    }
                }

                float tStep = 0.029;
                float tScale = 0.0195;
                float tStart = -2.0 * tStep;
                if (abs(pBase.y - 0.292) < 0.028) {
                    int ti = (int)floor((pBase.x - tStart) / tStep + 0.5);
                    if (ti >= 0 && ti < 5) {
                        int tch = (ti == 0) ? (hh / 10) : (ti == 1) ? (hh % 10) : (ti == 2) ? 37 : (ti == 3) ? (mm / 10) : (mm % 10);
                        float2 gp = (pBase - float2(tStart + ti * tStep, 0.292)) / tScale;
                        float colonPulse = (ti == 2) ? (0.85 + 0.15 * sin(Time * 3.14159)) : 1.0;
                        textMask = max(textMask, sampleGlyph(gp, tch, 0.105, false) * colonPulse);
                    }
                }

                float3 col = float3(colVal, colVal, colVal) * Intensity;
                col = lerp(col, float3(0.96, 0.97, 0.99) * max(Intensity, 0.85), saturate(textMask));

                if (CursorReactive > 0.5 && ClickAge < 1.8) {
                    float dClick = length((uv - Mouse.zw) * float2(aspect, 1.0));
                    float ring = exp(-abs(dClick - ClickAge * 0.45) * 38.0) * exp(-ClickAge * 2.4);
                    col += lerp(float3(0.88, 0.92, 0.98), AccentColor.rgb, 0.25) * ring * 0.45 * Intensity;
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

            float distCurve2(float2 p, float2 a, float2 ctrl, float2 b, out float tOut) {
                float2 mid = 0.25 * a + 0.5 * ctrl + 0.25 * b;
                float t0, t1;
                float d0 = distSeg(p, a, mid, t0);
                float d1 = distSeg(p, mid, b, t1);
                if (d0 <= d1) {
                    tOut = t0 * 0.5;
                    return d0;
                }
                tOut = 0.5 + t1 * 0.5;
                return d1;
            }

            float distCurve3(float2 p, float2 a, float2 ctrl, float2 b, out float tOut) {
                float2 p0 = a;
                float dMin = 10.0;
                tOut = 0.0;
                [unroll]
                for (int k = 1; k <= 3; k++) {
                    float t = (float)k / 3.0;
                    float u = 1.0 - t;
                    float2 p1 = u * u * a + 2.0 * u * t * ctrl + t * t * b;
                    float tSeg;
                    float d = distSeg(p, p0, p1, tSeg);
                    if (d < dMin) {
                        dMin = d;
                        tOut = lerp((float)(k - 1) / 3.0, t, tSeg);
                    }
                    p0 = p1;
                }
                return dMin;
            }

            void sampleWingFan(float2 p, float2 root, float2 dir, float2 perp, float flap, float scale, float timeVal, out float outBone, out float outMembrane, out float outEdgeGlow, out float outAura) {
                outBone = 10.0;
                outMembrane = 0.0;
                outEdgeGlow = 0.0;
                outAura = 0.0;

                float sweep = 0.80 + 0.20 * sin(flap);
                float lift = 0.18 * cos(flap);
                float wingSpan = 0.168 * scale * sweep;
                float rootX = 0.010 * scale;
                float2 rel = p - root;
                float sideDot = dot(rel, perp);
                float y = dot(rel, -dir);

                [unroll]
                for (int side = -1; side <= 1; side += 2) {
                    float fs = (float)side;
                    float x = sideDot * fs;
                    if (x > -0.025 * scale && x < wingSpan + 0.095 * scale) {
                        float nx = clamp((x - rootX) / max(wingSpan - rootX, 1e-4), 0.0, 1.0);
                        float elbowBump = sin(nx * 3.14159);
                        float yLead = lerp(-0.008, -0.004, nx) * scale - elbowBump * (0.048 * scale + lift * 0.032);
                        float yTrailBase = lerp(0.064, -0.004, nx) * scale + elbowBump * (0.048 * scale) - lift * 0.030 * nx;

                        float sparPhase = nx * 5.0;
                        float scallopArch = sin(frac(sparPhase) * 3.14159);
                        float yTrail = yTrailBase - scallopArch * (0.017 * scale * (1.0 - 0.30 * nx));

                        float xBoundDist = max(rootX - x, x - wingSpan);
                        float yBoundDist = max(yLead - y, y - yTrail);
                        float memDist = max(xBoundDist, yBoundDist);

                        if (memDist < 0.095 * scale) {
                            float memMask = smoothstep(0.0025, -0.0020, memDist);
                            float chordFrac = saturate((y - yLead) / max(yTrail - yLead, 0.012 * scale));
                            float electricRipple = 0.5 + 0.5 * sin(nx * 22.0 - timeVal * 5.5 + chordFrac * 8.0);
                            float memBody = memMask * (0.20 + 0.34 * exp(-chordFrac * 2.2) + 0.14 * electricRipple);
                            outMembrane = max(outMembrane, memBody);

                            float trailEdgeDist = abs(y - yTrail) + max(0.0, xBoundDist) * 2.0;
                            float edgeGlow = exp(-trailEdgeDist * (240.0 / max(scale, 0.55)));
                            outEdgeGlow = max(outEdgeGlow, edgeGlow);
                            float auraFade = smoothstep(0.095 * scale, 0.045 * scale, max(0.0, memDist));
                            outAura = max(outAura, exp(-max(0.0, memDist) * (44.0 / max(scale, 0.55))) * 0.72 * auraFade);
                        }

                        // Leading wing arm bone (shoulder -> forward elbow -> swept wingtip)
                        float2 shoulder = root + perp * fs * rootX + dir * (0.008 * scale);
                        float2 elbow = root + perp * fs * lerp(rootX, wingSpan, 0.44) + dir * (0.052 * scale + lift * 0.032);
                        float2 wingTip = root + perp * fs * wingSpan + dir * (0.004 * scale + lift * 0.008);
                        float tArm1, tArm2;
                        float dArm = min(
                            distSeg(p, shoulder, elbow, tArm1) - lerp(0.0032, 0.0024, tArm1) * scale,
                            distSeg(p, elbow, wingTip, tArm2) - lerp(0.0024, 0.0008, tArm2) * scale);
                        outBone = min(outBone, dArm);

                        // Elbow spur claw
                        float tSpur;
                        float dSpur = distSeg(p, elbow, elbow + perp * fs * (0.008 * scale) + dir * (0.015 * scale), tSpur) - lerp(0.0018, 0.0003, tSpur) * scale;
                        outBone = min(outBone, dSpur);

                        // 5 anatomical wing finger spars terminating at the pointed scallop tips
                        [loop]
                        for (int r = 0; r < 5; r++) {
                            float uTip = (float)(r + 1) * 0.20;
                            float uRoot = 0.18 + (float)r * 0.155;
                            float2 sStart = (uRoot < 0.44)
                                ? lerp(shoulder, elbow, uRoot / 0.44)
                                : lerp(elbow, wingTip, (uRoot - 0.44) / 0.56);
                            float tipX = lerp(rootX, wingSpan, uTip);
                            float tipBump = sin(uTip * 3.14159);
                            float tipY = lerp(0.064, -0.004, uTip) * scale + tipBump * (0.048 * scale) - lift * 0.030 * uTip;
                            float2 sEnd = root + perp * fs * tipX - dir * tipY;
                            float2 sCtrl = lerp(sStart, sEnd, 0.46) + perp * fs * (0.014 * scale) + dir * (0.010 * scale);
                            float tSpar;
                            float dSpar = distCurve2(p, sStart, sCtrl, sEnd, tSpar);
                            outBone = min(outBone, dSpar - lerp(0.0020, 0.0005, tSpar) * scale);
                        }
                    }
                }
            }

            float sampleLightningBolt(float2 p, float2 a, float2 b, float seed) {
                float dMin = 10.0;
                float2 prev = a;
                [unroll]
                for (int s = 1; s <= 5; s++) {
                    float fs = (float)s / 5.0;
                    float2 mid = lerp(a, b, fs);
                    float2 dir = normalize(b - a + 1e-4);
                    float2 perp = float2(-dir.y, dir.x);
                    float jitter = (s == 5) ? 0.0 : (hash21(float2((float)s * 7.3, seed)) - 0.5) * 0.045;
                    float2 cur = mid + perp * jitter;
                    float tS;
                    dMin = min(dMin, distSeg(p, prev, cur, tS));
                    prev = cur;
                }
                return dMin;
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 p = (input.uv - 0.5) * float2(aspect, 1.0);
                float flapPhase = ExtraParams.x;
                float lAge = ExtraParams.z;
                float lSeed = ExtraParams.w;

                float bgGlow = exp(-dot(p * 1.15, p * 1.15));
                float3 col = lerp(float3(0.003, 0.009, 0.024), float3(0.014, 0.044, 0.105), bgGlow);

                float2 joints[16];
                [unroll]
                for (int k = 0; k < 8; k++) {
                    joints[k * 2] = DragonJoints[k].xy;
                    joints[k * 2 + 1] = DragonJoints[k].zw;
                }

                float boltEnv = max(exp(-lAge * 3.8) * step(lAge, 0.9), exp(-ClickAge * 3.5) * step(ClickAge, 0.95));
                float2 dj0 = p - joints[0];
                float2 dj3 = p - joints[3];
                float2 dj6 = p - joints[6];
                float2 dj10 = p - joints[10];
                float2 dj15 = p - joints[15];
                float minJointDistSq = min(min(dot(dj0, dj0), dot(dj3, dj3)), min(min(dot(dj6, dj6), dot(dj10, dj10)), dot(dj15, dj15)));
                float cullRadiusSq = (boltEnv > 0.02) ? 0.28 : 0.18;
                if (minJointDistSq > cullRadiusSq) {
                    return float4(saturate(col), 1.0);
                }

                float dSpineMin = 10.0;
                float dPlatesMin = 10.0;
                float dWingBoneMin = 10.0;
                float wingMembrane = 0.0;
                float wingEdgeGlow = 0.0;
                float wingAura = 0.0;
                float plateShade = 0.0;
                float nodeGlow = 0.0;

                [loop]
                for (int i = 0; i < 15; i++) {
                    float2 a = joints[i];
                    float2 b = joints[i + 1];
                    float2 dir = normalize(a - b + 1e-4);
                    float2 perp = float2(-dir.y, dir.x);

                    float tSeg;
                    float dSeg = distSeg(p, a, b, tSeg);
                    float fuSeg = ((float)i + tSeg) / 15.0;
                    float fuSegCurve = sqrt(fuSeg) * 0.65 + fuSeg * 0.35;
                    dSpineMin = min(dSpineMin, dSeg - lerp(0.0050, 0.0010, fuSegCurve));

                    if (dSeg < 0.068) {
                        [unroll]
                        for (int sub = 0; sub < 2; sub++) {
                            float fu = ((float)i + (float)sub * 0.5) / 15.0;
                            float2 stPos = lerp(a, b, (float)sub * 0.5);
                            float fuCurve = sqrt(fu) * 0.65 + fu * 0.35;
                            float ribBulge = 0.017 * exp(-pow((fu - 0.32) * 5.2, 2.0));
                            float scaleW = lerp(0.022, 0.0044, fuCurve) + ribBulge;
                            float2 dSt = p - stPos;
                            float stDistSq = dot(dSt, dSt);
                            float maxHookR = scaleW * 2.3 + 0.008;

                            if (stDistSq < maxHookR * maxHookR) {
                                float2 hookTipL = stPos + perp * scaleW - dir * (scaleW * 1.15);
                                float2 hookTipR = stPos - perp * scaleW - dir * (scaleW * 1.15);
                                float2 hookCtrlL = stPos + perp * (scaleW * 0.96) + dir * (scaleW * 0.20);
                                float2 hookCtrlR = stPos - perp * (scaleW * 0.96) + dir * (scaleW * 0.20);

                                float tL, tR;
                                float dHL = distCurve2(p, stPos + dir * (scaleW * 0.32), hookCtrlL, hookTipL, tL) - lerp(0.0030, 0.0006, tL) * (1.0 - fu * 0.50);
                                float dHR = distCurve2(p, stPos + dir * (scaleW * 0.32), hookCtrlR, hookTipR, tR) - lerp(0.0030, 0.0006, tR) * (1.0 - fu * 0.50);
                                float dPlate = min(dHL, dHR);
                                if (dPlate < dPlatesMin) {
                                    dPlatesMin = dPlate;
                                    plateShade = 1.0 - fu * 0.45;
                                }

                                float stDist = sqrt(stDistSq);
                                float dKeel = stDist - min(scaleW * 0.28, 0.0075);
                                dPlatesMin = min(dPlatesMin, dKeel);
                                nodeGlow += exp(-stDist * lerp(88.0, 200.0, fu)) * lerp(0.42, 0.16, fu);
                            }
                        }
                    }
                }

                // Front & rear scalloped wings (generous bounds so aura never clips into a circle)
                if (dot(dj3, dj3) < 0.15) {
                    float2 wDir1 = normalize(joints[3] - joints[4] + 1e-4);
                    float2 wPerp1 = float2(-wDir1.y, wDir1.x);
                    float wb, wm, weg, wa;
                    sampleWingFan(p, joints[3], wDir1, wPerp1, flapPhase, 1.08, Time, wb, wm, weg, wa);
                    dWingBoneMin = min(dWingBoneMin, wb);
                    wingMembrane = max(wingMembrane, wm);
                    wingEdgeGlow = max(wingEdgeGlow, weg);
                    wingAura = max(wingAura, wa);
                }
                float2 dj8 = p - joints[8];
                if (dot(dj8, dj8) < 0.075) {
                    float2 wDir2 = normalize(joints[8] - joints[9] + 1e-4);
                    float2 wPerp2 = float2(-wDir2.y, wDir2.x);
                    float wb2, wm2, weg2, wa2;
                    sampleWingFan(p, joints[8], wDir2, wPerp2, flapPhase - 0.85, 0.66, Time, wb2, wm2, weg2, wa2);
                    dWingBoneMin = min(dWingBoneMin, wb2);
                    wingMembrane = max(wingMembrane, wm2 * 0.88);
                    wingEdgeGlow = max(wingEdgeGlow, weg2 * 0.85);
                    wingAura = max(wingAura, wa2 * 0.72);
                }

                // Spade / leaf tail fin at joints[15]
                if (dot(dj15, dj15) < 0.0036) {
                    float2 tDir = normalize(joints[14] - joints[15] + 1e-4);
                    float2 tPerp = float2(-tDir.y, tDir.x);
                    float tx = dot(dj15, -tDir);
                    float ty = abs(dot(dj15, tPerp));
                    if (tx > -0.006 && tx < 0.044) {
                        float tNorm = saturate(tx / 0.042);
                        float spadeW = sin(tNorm * 3.14159) * (0.017 - 0.006 * tNorm) + 0.002 * (1.0 - tNorm);
                        float dTailFin = max(ty - spadeW, max(-0.004 - tx, tx - 0.042));
                        dPlatesMin = min(dPlatesMin, dTailFin);
                        wingEdgeGlow = max(wingEdgeGlow, exp(-abs(dTailFin) * 260.0) * 0.8);
                    }
                }

                float2 head = joints[0];
                float dHeadAll = 10.0;
                float eyeMask = 0.0;
                if (dot(dj0, dj0) < 0.0064) {
                    float2 hDir = normalize(joints[0] - joints[1] + 1e-4);
                    float2 hPerp = float2(-hDir.y, hDir.x);
                    float2 snout = head + hDir * 0.038;
                    float2 jawL = head + hPerp * 0.015 - hDir * 0.002;
                    float2 jawR = head - hPerp * 0.015 - hDir * 0.002;
                    float2 hornL = head + hPerp * 0.030 - hDir * 0.048;
                    float2 hornR = head - hPerp * 0.030 - hDir * 0.048;
                    float tH1, tH2, tH3, tH4;
                    float dJaw = min(
                        distCurve3(p, snout, head + hPerp * 0.013 + hDir * 0.015, jawL, tH1) - lerp(0.0018, 0.0038, tH1),
                        distCurve3(p, snout, head - hPerp * 0.013 + hDir * 0.015, jawR, tH2) - lerp(0.0018, 0.0038, tH2));
                    float dHorns = min(
                        distCurve3(p, jawL, head + hPerp * 0.026 - hDir * 0.016, hornL, tH3) - lerp(0.0034, 0.0006, tH3),
                        distCurve3(p, jawR, head - hPerp * 0.026 - hDir * 0.016, hornR, tH4) - lerp(0.0034, 0.0006, tH4));
                    float skullBody = length(p - (head + hDir * 0.008)) - 0.013;
                    dHeadAll = min(min(dJaw, dHorns), skullBody);

                    float eyeL = length(p - (head + hPerp * 0.007 + hDir * 0.011));
                    float eyeR = length(p - (head - hPerp * 0.007 + hDir * 0.011));
                    eyeMask = smoothstep(0.0032, 0.0010, min(eyeL, eyeR));
                }

                float spineMask = smoothstep(0.0022, 0.0004, dSpineMin);
                float plateMask = smoothstep(0.0022, 0.0004, dPlatesMin);
                float wingBoneMask = smoothstep(0.0020, 0.0004, dWingBoneMin);
                float headMask = smoothstep(0.0024, 0.0005, dHeadAll);

                float3 deepCobalt = lerp(float3(0.06, 0.22, 0.68), AccentColor.rgb, 0.20);
                float3 electricBlue = float3(0.28, 0.68, 1.00);
                float3 royalViolet = float3(0.62, 0.26, 0.96);
                float3 goldAccent = float3(0.99, 0.88, 0.28);
                float3 coreWhite = float3(0.98, 0.99, 1.00);

                // Translucent glowing wing membrane (15% violet inner -> 80% cobalt outer) + spine aura
                float dMinAll = min(min(dSpineMin, dPlatesMin), min(dWingBoneMin, dHeadAll));
                float glow = exp(-max(0.0, dMinAll) * 58.0) * 0.42 + nodeGlow * 0.28 + wingAura * 0.26;
                col += lerp(deepCobalt, royalViolet, saturate(nodeGlow * 0.65)) * glow * Intensity;
                col += lerp(deepCobalt * 0.95, royalViolet, saturate(wingMembrane * 0.72)) * wingMembrane * 0.98 * Intensity;
                col += lerp(electricBlue, goldAccent, 0.35) * wingEdgeGlow * 0.68 * Intensity;

                float combined = saturate(max(max(spineMask, plateMask), max(wingBoneMask, headMask)));
                float edgeRim = exp(-abs(dMinAll) * 420.0);
                float3 bodyCol = lerp(deepCobalt * (0.72 + 0.38 * plateShade), electricBlue, saturate(edgeRim * 0.72 + wingBoneMask * 0.45));
                bodyCol = lerp(bodyCol, royalViolet, saturate(spineMask * 0.62));
                bodyCol = lerp(bodyCol, coreWhite, saturate(spineMask * 0.32 + headMask * 0.24));
                col = lerp(col, bodyCol * Intensity, combined);
                col = lerp(col, goldAccent * 1.15, eyeMask);

                // Subtle continuous electric crackle hugging the silhouette + periodic lightning bursts
                float arcNoise = hash21(floor(p * 110.0) + floor(Time * 18.0));
                float rimSparkle = exp(-abs(dMinAll) * 140.0) * step(0.93, arcNoise);
                col += lerp(goldAccent, coreWhite, 0.55) * rimSparkle * 0.55 * Intensity;

                if (boltEnv > 0.02) {
                    float activeSeed = (ClickAge < lAge) ? floor(ClickAge * 18.0) + 7.1 : lSeed + floor(lAge * 16.0);
                    float dBolts = 10.0;
                    [unroll]
                    for (int b = 0; b < 4; b++) {
                        int srcIdx = (b == 0) ? 0 : (b == 1 ? 3 : (b == 2 ? 6 : 10));
                        float angB = (hash21(float2((float)b * 13.7, activeSeed)) - 0.5) * 6.283;
                        float lenB = 0.14 + hash21(float2(activeSeed, (float)b * 5.1)) * 0.22;
                        float2 endPt = joints[srcIdx] + float2(cos(angB), sin(angB)) * lenB;
                        dBolts = min(dBolts, sampleLightningBolt(p, joints[srcIdx], endPt, activeSeed + (float)b * 3.1));
                    }
                    float boltCore = smoothstep(0.0042, 0.0008, dBolts);
                    float boltHalo = exp(-dBolts * 58.0);
                    col += lerp(goldAccent, coreWhite, boltCore) * (boltCore * 1.45 + boltHalo * 0.72) * boltEnv * Intensity;

                    [unroll]
                    for (int spk = 0; spk < 8; spk++) {
                        float2 spOrigin = joints[(spk * 2) % 14];
                        float sa = hash21(float2((float)spk * 19.3, activeSeed)) * 6.283;
                        float sr = (0.03 + 0.14 * saturate(lAge * 2.2)) * (0.4 + hash21(float2(activeSeed, (float)spk)));
                        float2 spPos = spOrigin + float2(cos(sa), sin(sa)) * sr;
                        float sdSpark = length(p - spPos);
                        col += lerp(goldAccent, coreWhite, 0.60) * exp(-sdSpark * 150.0) * boltEnv * 1.2 * Intensity;
                    }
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
        ReadOnlySpan<Vector4> dragonJoints = default,
        Vector4? dateOverride = null)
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
            DateParams = dateOverride ?? new Vector4((int)now.DayOfWeek, now.Day, now.Month, now.Year),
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
