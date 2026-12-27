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

            float evalLiquid(float2 p, float t, out float2 q, out float2 r) {
                q = float2(
                    fluidFbm(p * 0.88 + float2(t * 0.13, -t * 0.08)),
                    fluidFbm(p * 0.88 + float2(-t * 0.10 + 5.2, t * 0.12 + 1.7))
                );
                q += 0.20 * float2(sin(p.y * 1.25 + t * 0.30), cos(p.x * 1.15 - t * 0.25));

                float2 p1 = p + 1.38 * q;
                r = float2(
                    fluidFbm(p1 * 1.10 + float2(-t * 0.15 + 3.4, t * 0.11 + 8.1)),
                    fluidFbm(p1 * 1.10 + float2(t * 0.12 + 9.2, -t * 0.14 + 2.8))
                );
                r += 0.14 * float2(sin(q.y * 3.8 - t * 0.32), cos(q.x * 3.8 + t * 0.28));

                float2 p2 = p + 1.48 * r + 0.32 * q;
                float f = fluidFbm(p2 * 1.05 + float2(t * 0.09, -t * 0.07));
                f += 0.26 * sin(p2.x * 1.55 - p2.y * 1.25 + f * 3.0 + t * 0.24);
                return f;
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 p = (input.uv - 0.5) * float2(aspect, 1.0) * 1.85;
                float2 cursor = (Mouse.xy - 0.5) * float2(aspect, 1.0) * 1.85;
                float2 clickP = (Mouse.zw - 0.5) * float2(aspect, 1.0) * 1.85;
                float t = Time * Speed * 0.85;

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
                float f0 = evalLiquid(p, t, q, r);
                float fx = evalLiquid(p + float2(eps, 0.0), t, qUnused, rUnused);
                float fy = evalLiquid(p + float2(0.0, eps), t, qUnused, rUnused);

                float2 grad = float2(fx - f0, fy - f0) / eps;
                float3 N = normalize(float3(-grad.x * 1.35, -grad.y * 1.35, 1.0));

                float phase = f0 * 6.4 + (r.x - r.y) * 1.9;
                float ridge = exp(-pow(sin(phase) * 3.4, 2.0));
                float silkVeil = pow(saturate(0.5 + 0.5 * cos(phase * 0.5 + 0.85)), 4.2);
                float rimFilament = exp(-pow(sin(phase * 2.0 + 0.65) * 5.2, 2.0));

                float3 L1 = normalize(float3(0.55, -0.72, 0.45));
                float3 L2 = normalize(float3(-0.68, 0.52, 0.52));
                float3 H1 = normalize(L1 + float3(0.0, 0.0, 1.0));
                float3 H2 = normalize(L2 + float3(0.0, 0.0, 1.0));
                float spec1 = pow(saturate(dot(N, H1)), 22.0);
                float spec2 = pow(saturate(dot(N, H2)), 16.0);
                float fresnel = pow(1.0 - saturate(N.z), 2.5);

                float mixA = saturate(0.5 + 0.5 * sin(f0 * 4.4 + q.x * 2.6 + t * 0.14));
                float mixB = saturate(0.5 + 0.5 * cos(r.y * 3.4 - f0 * 2.8 - t * 0.11));

                float3 cCobalt = float3(0.05, 0.24, 0.98);
                float3 cCyan = float3(0.00, 0.90, 1.00);
                float3 cViolet = float3(0.54, 0.14, 0.98);
                float3 cMagenta = float3(0.96, 0.18, 0.56);

                float3 neonBase = lerp(cCobalt, cCyan, smoothstep(0.18, 0.82, mixA));
                neonBase = lerp(neonBase, cViolet, mixB * 0.52);
                neonBase = lerp(neonBase, cMagenta, pow(mixA * mixB, 1.8) * 0.55);
                neonBase = lerp(neonBase, AccentColor.rgb, 0.34);

                float bodyEnergy = ridge * 0.96 + silkVeil * 0.32 + rimFilament * 0.45;
                float foldGate = smoothstep(0.16, 0.82, ridge + rimFilament * 0.55 + fresnel * 0.38);

                float3 specCol1 = lerp(float3(0.82, 0.97, 1.0), neonBase * 1.1 + 0.35, 0.30);
                float3 specCol2 = lerp(cMagenta, float3(1.0, 0.78, 0.42), 0.58);

                // Deep OLED black backdrop (#000000-#03050a) in liquid troughs
                float3 col = float3(0.001, 0.002, 0.006) * foldGate;
                col += neonBase * bodyEnergy * foldGate * (0.90 + fresnel * 0.85);
                col += specCol1 * spec1 * foldGate * (0.35 + ridge * 0.95 + rimFilament * 0.55);
                col += specCol2 * spec2 * foldGate * (0.22 + fresnel * 0.70);

                if (CursorReactive > 0.5) {
                    col *= (1.0 + cursorGlow * 0.58);
                    col += lerp(cCyan, AccentColor.rgb, 0.45) * cursorGlow * 0.14;
                    if (ClickAge < 2.4) {
                        float3 pulseTint = lerp(cCyan, cMagenta, 0.5 + 0.5 * sin(ClickAge * 3.8));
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

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;
                float t = Time * Speed;
                float2 par = CursorReactive > 0.5 ? (Mouse.xy - 0.5) * float2(0.055, 0.032) : float2(0.0, 0.0);

                float horizon = 0.44 + par.y * 0.55;
                float2 sunPos = float2(0.46 - par.x * 0.80, horizon - 0.145 - par.y * 0.30);

                float skyY = saturate((horizon - uv.y) / max(horizon, 0.01));
                float3 upperSlate = float3(0.56, 0.67, 0.72);
                float3 midPeach = float3(0.95, 0.65, 0.40);
                float3 horizonGold = lerp(float3(1.00, 0.75, 0.36), AccentColor.rgb, 0.18);

                float3 skyCol = lerp(horizonGold, midPeach, smoothstep(0.0, 0.38, skyY));
                skyCol = lerp(skyCol, upperSlate, smoothstep(0.32, 0.96, skyY));
                float sunXGlow = exp(-pow((uv.x - sunPos.x) * 2.1, 2.0)) * exp(-abs(uv.y - horizon) * 4.5);
                skyCol += float3(0.30, 0.15, 0.03) * sunXGlow;

                float2 sd = (uv - sunPos) * float2(aspect, 1.0);
                float rSun = length(sd);
                float ang = atan2(sd.y, sd.x);

                float sunCore = smoothstep(0.044, 0.010, rSun);
                float corona = exp(-rSun * 14.0) * 0.85 + exp(-rSun * 4.8) * 0.44 + exp(-rSun * 1.8) * 0.18;
                float spokeA = pow(0.5 + 0.5 * cos(ang * 10.0 + 0.35 + sin(t * 0.15) * 0.05), 4.0);
                float spokeB = pow(0.5 + 0.5 * cos(ang * 6.0 - 0.85), 6.0);
                float sunRays = (spokeA * 0.24 + spokeB * 0.20) * exp(-rSun * 7.5) * smoothstep(0.012, 0.055, rSun);
                float downFan = smoothstep(-0.15, 0.65, sd.y / max(rSun, 1e-4));
                float godRays = (0.5 + 0.5 * sin(ang * 12.0 + t * 0.16)) * downFan * exp(-rSun * 2.8) * 0.10;

                float3 sunTint = lerp(float3(1.00, 0.74, 0.36), AccentColor.rgb, 0.16);
                skyCol += sunTint * (corona + sunRays + godRays) * Intensity;
                skyCol += float3(1.65, 1.56, 1.38) * sunCore * Intensity;

                float3 col = skyCol;

                if (uv.y >= horizon) {
                    float depth = max(uv.y - horizon, 0.002);
                    float z = 0.34 / depth;
                    float wx = (uv.x - 0.5 + par.x * 1.25) * aspect * z;
                    float wz = z + t * 1.45;

                    float detailFade = smoothstep(0.006, 0.14, depth);
                    float2 wp = float2(wx * 0.72, wz * 1.10);
                    float hC = cloudOceanFbm(wp);
                    float eps = 0.095;
                    float hZ = cloudOceanFbm(wp + float2(0.0, eps));
                    float hX = cloudOceanFbm(wp + float2(eps, 0.0));

                    float ripple = 0.5 + 0.5 * sin(wx * 2.6 + wz * 5.6 - t * 1.6);
                    float puff = pow(saturate((hC - 0.36) * 1.95), 1.25);
                    float slopeZ = (hC - hZ) / eps;
                    float slopeX = (hC - hX) / eps;
                    float lit = saturate(puff * 0.72 + slopeZ * 0.52 - slopeX * (uv.x - sunPos.x) * 0.38 + 0.06);
                    lit = pow(lit, 1.38);

                    float3 shadowSea = lerp(float3(0.065, 0.115, 0.145), float3(0.14, 0.21, 0.25), puff);
                    float3 midCloud = float3(0.58, 0.36, 0.22);
                    float3 goldCrest = lerp(float3(1.00, 0.68, 0.34), float3(1.00, 0.89, 0.68), smoothstep(0.58, 0.96, lit));

                    float3 seaCol = lerp(shadowSea, midCloud, smoothstep(0.14, 0.52, lit));
                    seaCol = lerp(seaCol, goldCrest, smoothstep(0.42, 0.90, lit));

                    float sunPath = exp(-pow((uv.x - sunPos.x) * (2.5 + depth * 1.8), 2.0));
                    float waterSparkle = pow(saturate(lit * 0.78 + ripple * 0.28 * detailFade), 2.8);
                    seaCol += lerp(float3(1.0, 0.66, 0.30), AccentColor.rgb, 0.12) * sunPath * (0.14 + waterSparkle * 0.32) * Intensity;

                    float horizonHaze = exp(-depth * 11.5);
                    float3 horizonMist = lerp(float3(0.99, 0.72, 0.38), float3(1.00, 0.86, 0.60), sunPath);
                    col = lerp(seaCol, horizonMist, horizonHaze);
                    col = lerp(col, skyCol, exp(-depth * 45.0) * 0.55);
                }

                // Diagonal lens-flare shaft & bokeh discs aligned with the sun
                float2 flareAxis = float2(0.055 * aspect, 0.62);
                float flareLen = length(flareAxis);
                float2 flareDir = flareAxis / flareLen;
                float along = dot(sd, flareDir);
                float perp = length(sd - flareDir * along);
                float shaft = exp(-perp * 38.0) * smoothstep(0.02, 0.18, along) * smoothstep(0.85, 0.08, along);
                col += float3(1.0, 0.52, 0.22) * shaft * 0.24 * Intensity;

                float2 b1 = sunPos + float2(0.032, 0.36);
                float2 b2 = sunPos + float2(0.044, 0.48);
                float2 b3 = sunPos + float2(0.056, 0.62);
                float dB1 = length((uv - b1) * float2(aspect, 1.0));
                float dB2 = length((uv - b2) * float2(aspect, 1.0));
                float dB3 = length((uv - b3) * float2(aspect, 1.0));
                float bokeh = smoothstep(0.015, 0.004, dB1) * 0.52
                            + (smoothstep(0.030, 0.012, dB2) * 0.34 + exp(-abs(dB2 - 0.025) * 180.0) * 0.18)
                            + smoothstep(0.045, 0.014, dB3) * 0.18;
                col += lerp(float3(1.0, 0.58, 0.24), AccentColor.rgb, 0.18) * bokeh * Intensity;

                // Dark layered foreground mountain ridges with golden valley mist & cursor parallax
                float mxL = uv.x + par.x * 2.2;
                float leftPeak = 1.04
                    - 0.30 * exp(-pow((mxL - 0.14) / 0.17, 2.0))
                    - 0.14 * exp(-pow((mxL + 0.02) / 0.14, 2.0))
                    - 0.09 * exp(-pow((mxL - 0.30) / 0.10, 2.0));
                leftPeak -= (smoothValNoise(float2(mxL * 14.0, 2.3)) - 0.5) * 0.045;
                leftPeak -= (smoothValNoise(float2(mxL * 38.0, 7.1)) - 0.5) * 0.016;
                leftPeak += par.y * 1.1;

                float mxR = uv.x + par.x * 2.0;
                float rightPeak = 1.06
                    - 0.22 * exp(-pow((mxR - 0.84) / 0.13, 2.0))
                    - 0.12 * exp(-pow((mxR - 0.98) / 0.12, 2.0));
                rightPeak -= (smoothValNoise(float2(mxR * 16.0, 11.4)) - 0.5) * 0.036;
                rightPeak -= (smoothValNoise(float2(mxR * 42.0, 4.9)) - 0.5) * 0.014;
                rightPeak += par.y * 1.1;

                float ridgeY = min(leftPeak, rightPeak);
                float mistBand = exp(-abs(uv.y - (ridgeY + 0.02)) * 22.0) * smoothstep(0.55, 0.92, uv.y);
                col += float3(0.96, 0.64, 0.34) * mistBand * 0.24 * Intensity;

                float mtnMask = smoothstep(ridgeY - 0.003, ridgeY + 0.004, uv.y);
                float rimEdge = exp(-abs(uv.y - ridgeY) * 180.0) * smoothstep(0.60, 0.98, uv.y);
                float3 mtnCol = float3(0.024, 0.024, 0.028) + float3(0.18, 0.10, 0.05) * rimEdge;
                col = lerp(col, mtnCol, mtnMask);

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

        ["infinity_runner"] = CommonHeader + """
            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 uv = input.uv;

                float playerX = CustomParams.x;
                float chunkProgress = CustomParams.y;
                float curSpeed = max(CustomParams.z, 0.5);
                float boostFlash = saturate(CustomParams.w);
                float tilt = ExtraParams.x;
                int diff = clamp((int)ExtraParams.y, 0, 2);
                float hitFlash = saturate(ExtraParams.z);

                float2 p = (uv - 0.5) * float2(aspect, 1.0);
                float c = cos(tilt), s = sin(tilt);
                p = float2(p.x * c - p.y * s, p.x * s + p.y * c);

                float horizon = -0.14;
                float3 neonGreen = lerp((diff == 2) ? float3(0.20, 0.98, 0.50) : float3(0.10, 0.94, 0.36), float3(0.12, 0.92, 1.0), boostFlash * 0.55);
                float3 boostCyan = float3(0.08, 0.90, 1.00);
                float3 gemBlue = float3(0.20, 0.68, 1.00);
                float3 hazardRed = float3(0.98, 0.20, 0.26);

                float skyFade = saturate((horizon - p.y) / 0.55);
                float3 col = lerp(float3(0.11, 0.13, 0.12), float3(0.02, 0.03, 0.025), skyFade);

                if (p.y <= horizon) {
                    float bx = floor((p.x + playerX * 0.14) * 11.0);
                    float bh = 0.08 + hash21(float2(bx, 11.0)) * 0.28;
                    float hDist = horizon - p.y;
                    if (hDist < bh) {
                        float2 bg = abs(frac(float2((p.x + playerX * 0.14) * 11.0, hDist * 18.0)) - 0.5);
                        float bLine = 1.0 - smoothstep(0.0, 0.075, min(bg.x, bg.y));
                        col = lerp(col, float3(0.02, 0.04, 0.025), 0.72);
                        col += neonGreen * bLine * 0.42 * Intensity;
                    }
                } else {
                    float depth = max(p.y - horizon, 0.008);
                    float z = 0.28 / depth;
                    float x = (p.x + playerX * 0.28) * z;
                    float fade = smoothstep(0.0, 0.18, depth);

                    float chunkFrac = frac(chunkProgress);
                    float worldZ = z + chunkFrac * 6.0;
                    int slot = clamp((int)floor(worldZ / 6.0), 0, 7);
                    float localZ = frac(worldZ / 6.0);
                    float4 seg = DragonJoints[slot];
                    int zoneType = clamp((int)round(seg.x), 0, 9);
                    float zOff = seg.y;
                    float zSeed = seg.z;
                    float zGem = seg.w;

                    float halfW = (diff == 0) ? 1.75 : (diff == 2 ? 1.38 : 1.55);
                    float trackMin = -halfW;
                    float trackMax = halfW;
                    bool onTrack = (x >= trackMin && x <= trackMax);

                    if (zoneType == 0) {
                        onTrack = abs(abs(x) - 0.88) < 0.52;
                    } else if (zoneType == 5) {
                        float cBeam = zOff * 0.45;
                        onTrack = abs(x - cBeam) < 0.56;
                        trackMin = cBeam - 0.56;
                        trackMax = cBeam + 0.56;
                    } else if (zoneType == 7) {
                        if (localZ > 0.46 && localZ < 0.58)
                            onTrack = false;
                    } else if (zoneType == 9) {
                        float sCenter = sin(localZ * 6.28318) * 0.55 * sign(zOff);
                        onTrack = abs(x - sCenter) < 0.92;
                        trackMin = sCenter - 0.92;
                        trackMax = sCenter + 0.92;
                    }

                    if (onTrack) {
                        float2 g = abs(frac(float2(x * 1.25, worldZ * 0.65)) - 0.5);
                        float gridLine = 1.0 - smoothstep(0.0, 0.055, min(g.x, g.y));
                        float edgeDist = min(abs(x - trackMin), abs(x - trackMax));
                        if (zoneType == 0)
                            edgeDist = abs(abs(abs(x) - 0.88) - 0.52);
                        float edgeLine = smoothstep(0.08, 0.0, edgeDist);

                        col = float3(0.015, 0.032, 0.020);
                        col += neonGreen * (gridLine * 0.72 + edgeLine * 1.15) * fade * Intensity;

                        if (zoneType == 1) {
                            float rib = 1.0 - smoothstep(0.0, 0.09, abs(frac(localZ * 4.0) - 0.5));
                            float archSide = smoothstep(0.75, 1.55, abs(x));
                            col += neonGreen * rib * (0.25 + archSide * 0.65) * fade * Intensity;
                        }

                        if (zoneType == 2 || (zoneType == 7 && localZ > 0.16 && localZ < 0.42)) {
                            float chev = abs(frac(localZ * 3.5 - abs(x) * 0.6 - Time * 2.2) - 0.5);
                            if (abs(x - zOff * 0.35) < 0.55 && localZ > 0.18 && localZ < 0.78) {
                                float pad = 1.0 - smoothstep(0.0, 0.16, chev);
                                col += boostCyan * pad * 0.95 * fade * Intensity;
                            }
                        }

                        if (zoneType == 3 && localZ > 0.44 && localZ < 0.54) {
                            bool blocked = (zOff >= 0.0) ? (x > -0.05) : (x < 0.05);
                            if (blocked)
                                col += hazardRed * 1.10 * fade * Intensity;
                        }

                        if (zoneType == 4) {
                            for (int b = 0; b < 3; b++) {
                                float bz = 0.22 + b * 0.28;
                                float bx = (b == 1 ? -0.52 : 0.52) * sign(zOff);
                                if (abs(localZ - bz) < 0.055 && abs(x - bx) < 0.32)
                                    col += hazardRed * 1.05 * fade * Intensity;
                            }
                        }

                        if (zoneType == 6 && localZ > 0.36 && localZ < 0.60 && abs(x) > 0.62) {
                            col += hazardRed * 0.95 * fade * Intensity;
                        }

                        if (zoneType == 8 && localZ > 0.44 && localZ < 0.54) {
                            float barX = sin(Time * (2.2 + diff * 0.85) + zSeed * 6.283) * 0.82;
                            if (abs(x - barX) < 0.44)
                                col += float3(1.0, 0.36, 0.14) * 1.15 * fade * Intensity;
                        }

                        if (zGem > 0.5 && (zoneType == 0 || zoneType == 1 || zoneType == 6 || zoneType == 9)) {
                            float gx = (zoneType == 9) ? sin(localZ * 6.28318) * 0.55 * sign(zOff) : (zoneType == 0 ? 0.88 * sign(zOff) : 0.0);
                            float gRep = frac(localZ * 5.0) - 0.5;
                            float gd = abs(x - gx) * 1.4 + abs(gRep) * 0.8;
                            if (gd < 0.22)
                                col += gemBlue * smoothstep(0.22, 0.04, gd) * 1.1 * fade * Intensity;
                        }
                    } else {
                        float side = abs(x) - halfW;
                        if (side > 0.45) {
                            float towerId = floor(worldZ * 0.24) + sign(x) * 19.0;
                            float th = 0.22 + hash21(float2(towerId, floor(side * 0.5))) * 0.65;
                            float2 tg = abs(frac(float2(side * 1.25, worldZ * 0.55)) - 0.5);
                            float tLine = 1.0 - smoothstep(0.0, 0.065, min(tg.x, tg.y));
                            col += neonGreen * tLine * fade * 0.36 * th * Intensity;
                        }
                    }
                }

                float speedFactor = saturate((curSpeed - 1.15) * 0.38 + boostFlash * 0.70);
                if (speedFactor > 0.02) {
                    float ang = atan2(p.y, p.x);
                    float rDist = length(p);
                    float streak = pow(0.5 + 0.5 * sin(ang * 48.0 + floor(Time * 22.0) * 1.7), 26.0);
                    float edgeMask = smoothstep(0.52, 0.90, rDist);
                    col += lerp(neonGreen, boostCyan, 0.55) * streak * edgeMask * speedFactor * 0.42 * Intensity;
                }

                float2 ballCenter = float2(playerX * 0.025, 0.23);
                float2 bp = p - ballCenter;
                float r = 0.088;
                float dBall = length(bp);
                if (dBall < r) {
                    float nz = sqrt(max(0.0, r * r - dBall * dBall)) / r;
                    float3 nrm = float3(bp / r, nz);
                    float lat = abs(frac((nrm.y + chunkProgress * 2.2) * 3.0) - 0.5);
                    float lon = abs(frac((atan2(nrm.x, nrm.z) + playerX * 0.45) * 1.273) - 0.5);
                    float wire = 1.0 - smoothstep(0.0, 0.095, min(lat, lon));
                    float rim = smoothstep(r, r - 0.015, dBall);
                    col = lerp(col, float3(0.015, 0.025, 0.02), rim * 0.94);
                    float3 ballCol = lerp(neonGreen, hazardRed, hitFlash * 0.75);
                    col += ballCol * wire * 1.25 * Intensity;
                }
                col += lerp(neonGreen, hazardRed, hitFlash * 0.75) * exp(-abs(dBall - r) * 52.0) * (0.55 + boostFlash * 0.45) * Intensity;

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
                float2 duvBadge = (uv - float2(0.86, 0.055)) / float2(0.009, 0.022);
                if (duvBadge.x >= 0.0 && duvBadge.x <= 1.0 && duvBadge.y >= 0.0 && duvBadge.y <= 1.0) {
                    int px = clamp((int)(duvBadge.x * 3.0), 0, 2);
                    int py = clamp((int)(duvBadge.y * 5.0), 0, 4);
                    int glyphBits[3] = { 31207, 24429, 23533 };
                    int bit = (4 - py) * 3 + (2 - px);
                    if (((glyphBits[diffGlyph] >> bit) & 1) != 0)
                        col += diffCol;
                }
                col += float3(0.98, 0.80, 0.08) * sampleDigit3x5(lvTens, (uv - float2(0.88, 0.055)) / float2(0.009, 0.022));
                col += float3(0.98, 0.80, 0.08) * sampleDigit3x5(lvOnes, (uv - float2(0.892, 0.055)) / float2(0.009, 0.022));

                // Alien sprites in upper formation (level-based patterns + CPU-synced sway)
                int bossRows[8] = { 24, 60, 126, 219, 255, 90, 165, 66 };
                int butterflyRows[8] = { 36, 126, 219, 255, 255, 126, 36, 66 };
                int beeRows[8] = { 24, 60, 126, 255, 219, 126, 36, 66 };
                int shipRows[8] = { 24, 24, 60, 60, 126, 255, 219, 129 };

                int aliveMask = (int)CustomParams.z;
                int pattern = (level - 1) % 4;
                float sway = frac(ExtraParams.x) - 0.5;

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

            float sampleWingFan(float2 p, float2 root, float2 dir, float2 perp, int count, float scale) {
                float dMin = 10.0;
                [unroll]
                for (int side = -1; side <= 1; side += 2) {
                    float fs = (float)side;
                    for (int r = 0; r < 7; r++) {
                        if (r >= count) break;
                        float fr = (float)r / max((float)(count - 1), 1.0);
                        float len = lerp(0.165, 0.058, fr) * scale;
                        float2 lead = perp * fs * lerp(0.55, 1.0, fr) + dir * lerp(0.55, -0.35, fr);
                        float2 tail = perp * fs * lerp(0.65, 0.30, fr) - dir * lerp(0.75, 1.10, fr);
                        float2 p0 = root;
                        float2 p1 = root + normalize(lerp(lead, tail, 0.15)) * (len * 0.36);
                        float2 p2 = root + normalize(lerp(lead, tail, 0.52)) * (len * 0.72);
                        float2 p3 = root + normalize(tail) * len;
                        float t1, t2, t3;
                        dMin = min(dMin, distSeg(p, p0, p1, t1));
                        dMin = min(dMin, distSeg(p, p1, p2, t2));
                        dMin = min(dMin, distSeg(p, p2, p3, t3));
                    }
                }
                return dMin;
            }

            float4 main(PSIn input) : SV_TARGET {
                float aspect = Resolution.x / max(Resolution.y, 1.0);
                float2 p = (input.uv - 0.5) * float2(aspect, 1.0);

                float bgGlow = exp(-dot(p * 1.15, p * 1.15));
                float3 col = lerp(float3(0.008, 0.018, 0.026), float3(0.026, 0.068, 0.088), bgGlow);

                float2 joints[16];
                [unroll]
                for (int k = 0; k < 8; k++) {
                    joints[k * 2] = DragonJoints[k].xy;
                    joints[k * 2 + 1] = DragonJoints[k].zw;
                }

                float dSpineMin = 10.0;
                float dVertebraMin = 10.0;
                float dWingMin = 10.0;
                float nodeGlow = 0.0;

                [unroll]
                for (int i = 0; i < 15; i++) {
                    float tSeg;
                    float d = distSeg(p, joints[i], joints[i + 1], tSeg);
                    dSpineMin = min(dSpineMin, d);

                    float2 dir = normalize(joints[i] - joints[i + 1] + 1e-4);
                    float2 perp = float2(-dir.y, dir.x);

                    [unroll]
                    for (int sub = 0; sub < 2; sub++) {
                        float fu = (i + sub * 0.5) / 15.0;
                        float2 stPos = lerp(joints[i], joints[i + 1], sub * 0.5);
                        float w = lerp(0.026, 0.004, pow(fu, 0.72));
                        float2 ribL = stPos + perp * w - dir * (w * 0.92);
                        float2 ribR = stPos - perp * w - dir * (w * 0.92);
                        float t1, t2;
                        dVertebraMin = min(dVertebraMin, min(distSeg(p, stPos, ribL, t1), distSeg(p, stPos, ribR, t2)));
                        nodeGlow += exp(-length(p - stPos) * lerp(95.0, 210.0, fu)) * lerp(0.55, 0.22, fu);
                    }

                    if (i == 3)
                        dWingMin = min(dWingMin, sampleWingFan(p, joints[3], dir, perp, 7, 1.0));
                    if (i == 7)
                        dWingMin = min(dWingMin, sampleWingFan(p, joints[7], dir, perp, 5, 0.72));
                }

                float2 head = joints[0];
                float2 headDir = normalize(joints[0] - joints[1] + 1e-4);
                float2 headPerp = float2(-headDir.y, headDir.x);
                float2 snout = head + headDir * 0.036;
                float2 cheekL = head + headPerp * 0.015 - headDir * 0.004;
                float2 cheekR = head - headPerp * 0.015 - headDir * 0.004;
                float ht1, ht2, ht3, ht4;
                float dHead = min(
                    min(distSeg(p, snout, cheekL, ht1), distSeg(p, snout, cheekR, ht2)),
                    min(distSeg(p, cheekL, head - headDir * 0.016, ht3), distSeg(p, cheekR, head - headDir * 0.016, ht4)));
                float skullFill = smoothstep(0.011, 0.002, length(p - (head + headDir * 0.008)));

                float hw1, hw2;
                float dHorns = min(
                    distSeg(p, cheekL, head + headPerp * 0.034 - headDir * 0.052, hw1),
                    distSeg(p, cheekR, head - headPerp * 0.034 - headDir * 0.052, hw2));

                float spineLine = smoothstep(0.0038, 0.0008, dSpineMin);
                float ribMask = smoothstep(0.0042, 0.0010, dVertebraMin);
                float wingMask = smoothstep(0.0032, 0.0007, dWingMin);
                float headMask = max(smoothstep(0.0048, 0.0012, min(dHead, dHorns)), skullFill);

                float3 dragonTint = lerp(float3(0.68, 0.95, 0.96), AccentColor.rgb, 0.35);
                float3 coreWhite = float3(0.96, 1.00, 1.00);

                float combined = saturate(spineLine + ribMask * 0.92 + wingMask * 0.85 + headMask);
                float glow = exp(-min(dSpineMin, min(dVertebraMin, dWingMin)) * 55.0) * 0.35 + nodeGlow * 0.35;

                col += dragonTint * glow * Intensity;
                col = lerp(col, lerp(dragonTint, coreWhite, saturate(spineLine * 0.55 + headMask * 0.7)) * Intensity, combined);

                if (ClickAge < 1.5) {
                    float dBreath = length(p - snout);
                    float breath = exp(-abs(dBreath - ClickAge * 0.45) * 42.0) * exp(-ClickAge * 2.6);
                    col += lerp(dragonTint, coreWhite, 0.5) * breath * 0.75 * Intensity;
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
