using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ProjectWall.Core.Media;

namespace ProjectWall.UI;

internal static class InteractivePreviewGenerator
{
    private const int Width = 240;
    private const int Height = 135;

    public static string EnsurePreviewPng(string thumbnailsDir, string presetId)
    {
        Directory.CreateDirectory(thumbnailsDir);
        var path = Path.Combine(thumbnailsDir, $"interactive_{presetId}_v3.png");
        if (File.Exists(path))
            return path;

        if (presetId.StartsWith("preset_", StringComparison.OrdinalIgnoreCase) &&
            BuiltInWebPresets.ResolveEntry(presetId) is { } webEntry)
        {
            var bundledPreview = Path.Combine(webEntry.RootDir, "preview.png");
            if (File.Exists(bundledPreview))
            {
                var tmpCopy = $"{path}.{Guid.NewGuid():N}.tmp";
                File.Copy(bundledPreview, tmpCopy, overwrite: true);
                File.Move(tmpCopy, path, overwrite: true);
                return path;
            }
        }

        var pixels = new byte[Width * Height * 4];
        switch (presetId)
        {
            case "constellation_pulse":
                DrawConstellation(pixels);
                break;
            case "liquid_aurora":
                DrawLiquidAurora(pixels);
                break;
            case "cyber_horizon":
                DrawCyberHorizon(pixels);
                break;
            case "minimal_clock_grid":
                DrawMinimalClock(pixels);
                break;
            case "infinity_runner":
                DrawInfinityRunner(pixels);
                break;
            case "retro_arcade":
                DrawRetroArcade(pixels);
                break;
            case "white_dragon":
                DrawWhiteDragon(pixels);
                break;
            case "preset_cyber_deck":
                DrawCyberDeck(pixels);
                break;
            case "preset_fluid_ink":
                DrawFluidInk(pixels);
                break;
            case "preset_zen_pond":
                DrawZenPond(pixels);
                break;
            case "preset_grand_piano":
                DrawGrandPiano(pixels);
                break;
            case "preset_gravity_sand":
                DrawGravitySand(pixels);
                break;
            case "preset_arcade_pinball":
                DrawArcadePinball(pixels);
                break;
            case "preset_reactor_core":
                DrawReactorCore(pixels);
                break;
            case "preset_holi_burst":
                DrawHoliBurst(pixels);
                break;
            case "preset_winged_dragon":
                DrawWhiteDragon(pixels);
                break;
            case "preset_reptile_cursor":
                DrawReptileCursor(pixels);
                break;
            case "preset_silk_studio":
                DrawSilkStudio(pixels);
                break;
            case "preset_swarm_bugs":
                DrawSwarmBugs(pixels);
                break;
            case "preset_void_invaders":
                DrawRetroArcade(pixels);
                break;
            default:
                FillRect(pixels, 0, 0, Width, Height, 15, 23, 42);
                break;
        }

        var bmp = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, pixels, Width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        using (var fs = File.Create(tmp))
            encoder.Save(fs);
        File.Move(tmp, path, overwrite: true);
        return path;
    }

    private static void DrawConstellation(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 7, 11, 25);
        (int X, int Y)[] nodes =
        [
            (34, 30), (78, 52), (118, 28), (156, 66), (204, 38),
            (48, 96), (98, 88), (140, 108), (192, 95), (124, 62)
        ];

        int[,] edges =
        {
            { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 4 }, { 1, 9 },
            { 9, 3 }, { 5, 6 }, { 6, 9 }, { 6, 7 }, { 7, 8 }, { 3, 8 }
        };

        for (var i = 0; i < edges.GetLength(0); i++)
        {
            var a = nodes[edges[i, 0]];
            var b = nodes[edges[i, 1]];
            DrawLine(p, a.X, a.Y, b.X, b.Y, 64, 156, 255);
        }

        foreach (var (x, y) in nodes)
            DrawGlowDot(p, x, y, 5, 210, 235, 255);
        DrawGlowDot(p, 124, 62, 8, 56, 189, 248);
    }

    private static void DrawLiquidAurora(byte[] p)
    {
        for (var y = 0; y < Height; y++)
        {
            var py = (y / (double)Height - 0.5) * 1.9;
            for (var x = 0; x < Width; x++)
            {
                var px = (x / (double)Width - 0.5) * (16.0 / 9.0) * 1.9;
                var qx = Math.Sin(py * 2.3 + px * 0.9) * 0.55 + Math.Cos(py * 4.1 - px * 1.7) * 0.22;
                var qy = Math.Cos(px * 2.1 - py * 1.1) * 0.55 + Math.Sin(px * 3.7 + py * 1.5) * 0.22;
                var rx = Math.Sin((py + qy) * 2.8 - (px + qx) * 1.4) * 0.45;
                var ry = Math.Cos((px + qx) * 2.6 + (py + qy) * 1.3) * 0.45;

                var f = Math.Sin((px + rx) * 2.1 + (py + ry) * 1.8) * 0.55
                      + Math.Cos((px - qx) * 3.3 - (py + ry) * 2.4) * 0.30;
                var phase = f * 6.4 + (rx - ry) * 2.0;
                var ridge = Math.Exp(-Math.Pow(Math.Sin(phase) * 3.3, 2.0));
                var veil = Math.Pow(Math.Clamp(0.5 + 0.5 * Math.Cos(phase * 0.5 + 0.8), 0.0, 1.0), 4.0);
                var spec = Math.Exp(-Math.Pow(Math.Sin(phase * 2.0 + 0.65) * 6.0, 2.0)) * ridge;

                var mixA = 0.5 + 0.5 * Math.Sin(f * 4.2 + qx * 2.5);
                var mixB = 0.5 + 0.5 * Math.Cos(ry * 3.4 - f * 2.8);

                var nr = 12.0 + mixA * 8.0 + mixB * 185.0;
                var ng = 68.0 + mixA * 165.0 - mixB * 48.0;
                var nb = 250.0 - mixB * 10.0;

                var gate = Math.Clamp((ridge + veil * 0.5 - 0.14) / 0.65, 0.0, 1.0);
                var energy = (ridge * 0.96 + veil * 0.32) * gate;
                var rr = Math.Clamp(nr * energy + spec * 155.0, 0.0, 255.0);
                var gg = Math.Clamp(ng * energy + spec * 195.0, 0.0, 255.0);
                var bb = Math.Clamp(nb * energy + spec * 225.0, 0.0, 255.0);
                SetPixel(p, x, y, (byte)rr, (byte)gg, (byte)bb);
            }
        }
    }

    private static void DrawCyberHorizon(byte[] p)
    {
        const int horizon = 59;
        const double sunX = 110.0;
        const double sunY = 40.0;

        for (var y = 0; y < Height; y++)
        {
            var ny = y / (double)Height;
            for (var x = 0; x < Width; x++)
            {
                var nx = x / (double)Width;
                var dx = (x - sunX) / Width * (16.0 / 9.0);
                var dy = (y - sunY) / Height;
                var rSun = Math.Sqrt(dx * dx + dy * dy);
                var ang = Math.Atan2(dy, dx);

                double rCol, gCol, bCol;
                if (y < horizon)
                {
                    var skyT = Math.Clamp((horizon - y) / (double)horizon, 0.0, 1.0);
                    var midMix = Math.Clamp(skyT / 0.42, 0.0, 1.0);
                    var topMix = Math.Clamp((skyT - 0.35) / 0.65, 0.0, 1.0);
                    rCol = 255.0 * (1.0 - midMix) + 242.0 * midMix;
                    gCol = 192.0 * (1.0 - midMix) + 166.0 * midMix;
                    bCol = 92.0 * (1.0 - midMix) + 102.0 * midMix;
                    rCol = rCol * (1.0 - topMix) + 143.0 * topMix;
                    gCol = gCol * (1.0 - topMix) + 171.0 * topMix;
                    bCol = bCol * (1.0 - topMix) + 184.0 * topMix;

                    var corona = Math.Exp(-rSun * 14.0) * 0.85 + Math.Exp(-rSun * 4.5) * 0.42;
                    var rays = Math.Pow(0.5 + 0.5 * Math.Cos(ang * 10.0 + 0.35), 4.0) * Math.Exp(-rSun * 7.2) * 0.25;
                    rCol += 255.0 * (corona + rays);
                    gCol += 192.0 * (corona + rays);
                    bCol += 96.0 * (corona + rays);
                    if (rSun < 0.044)
                    {
                        var core = Math.Clamp((0.044 - rSun) / 0.032, 0.0, 1.0);
                        rCol += 420.0 * core;
                        gCol += 400.0 * core;
                        bCol += 350.0 * core;
                    }
                }
                else
                {
                    var depth = Math.Max((y - horizon) / (double)Height, 0.004);
                    var z = 0.34 / depth;
                    var wx = (nx - 0.5) * (16.0 / 9.0) * z;
                    var n1 = 0.5 + 0.5 * Math.Sin(wx * 2.4 + Math.Cos(z * 3.1)) * Math.Cos(z * 3.4);
                    var sunPath = Math.Exp(-Math.Pow((nx - 0.46) * 2.8, 2.0));
                    var lit = Math.Clamp(n1 * 0.72 + sunPath * 0.32, 0.0, 1.0);
                    var haze = Math.Exp(-depth * 11.0);

                    rCol = (18.0 + lit * 228.0) * (1.0 - haze) + 252.0 * haze;
                    gCol = (30.0 + lit * 142.0) * (1.0 - haze) + 190.0 * haze;
                    bCol = (38.0 + lit * 64.0) * (1.0 - haze) + 106.0 * haze;
                }

                // Diagonal flare bokeh discs
                var b1 = Math.Sqrt(Math.Pow((nx - 0.492) * (16.0 / 9.0), 2.0) + Math.Pow(ny - 0.65, 2.0));
                var b2 = Math.Sqrt(Math.Pow((nx - 0.504) * (16.0 / 9.0), 2.0) + Math.Pow(ny - 0.77, 2.0));
                if (b1 < 0.018 || b2 < 0.032)
                {
                    var f = b1 < 0.018 ? 0.42 : 0.28;
                    rCol += 255.0 * f;
                    gCol += 148.0 * f;
                    bCol += 62.0 * f;
                }

                // Dark foreground mountain silhouettes
                var leftRidge = 1.04 - 0.31 * Math.Exp(-Math.Pow((nx - 0.14) / 0.17, 2.0))
                              - 0.12 * Math.Exp(-Math.Pow((nx + 0.01) / 0.13, 2.0))
                              + 0.015 * Math.Sin(nx * 46.0);
                var rightRidge = 1.05 - 0.21 * Math.Exp(-Math.Pow((nx - 0.85) / 0.14, 2.0))
                               + 0.012 * Math.Cos(nx * 52.0);
                if (ny > Math.Min(leftRidge, rightRidge))
                {
                    rCol = 10.0;
                    gCol = 10.0;
                    bCol = 12.0;
                }

                SetPixel(p, x, y,
                    (byte)Math.Clamp(rCol / (1.0 + rCol / 950.0), 0.0, 255.0),
                    (byte)Math.Clamp(gCol / (1.0 + gCol / 950.0), 0.0, 255.0),
                    (byte)Math.Clamp(bCol / (1.0 + bCol / 950.0), 0.0, 255.0));
            }
        }
    }

    private static void DrawMinimalClock(byte[] p)
    {
        for (var y = 0; y < Height; y++)
        {
            var ny = y / (double)Height;
            for (var x = 0; x < Width; x++)
            {
                var nx = x / (double)Width;
                var mist = Math.Exp(-Math.Pow((ny - 0.52) / 0.20, 2.0)) * Math.Exp(-Math.Pow((nx - 0.48) / 0.46, 2.0));
                var v = 8.0 + ny * 26.0 + mist * 125.0;

                // Distant ridge & central peak
                var farRidge = 0.56 - 0.09 * Math.Exp(-Math.Pow((nx - 0.30) / 0.14, 2.0)) - 0.07 * Math.Exp(-Math.Pow((nx - 0.70) / 0.15, 2.0));
                if (ny > farRidge) v = 48.0 + mist * 42.0;

                var rockPeak = 1.05 - 0.49 * Math.Exp(-Math.Pow((nx - 0.47) / 0.16, 2.0)) - 0.22 * Math.Exp(-Math.Pow((nx - 0.90) / 0.14, 2.0));
                if (ny > rockPeak) v = 6.0;

                var byteV = (byte)Math.Clamp(v, 0.0, 255.0);
                SetPixel(p, x, y, byteV, byteV, byteV);
            }
        }

        // Windswept pine silhouette on left
        DrawLine(p, 28, 128, 32, 62, 5, 5, 5);
        DrawGlowDot(p, 28, 66, 13, 6, 6, 6);
        DrawGlowDot(p, 16, 76, 11, 6, 6, 6);
        DrawGlowDot(p, 42, 74, 10, 6, 6, 6);

        // Straw-hat samurai silhouette atop central peak
        FillRect(p, 110, 66, 4, 10, 4, 4, 4);
        DrawLine(p, 105, 65, 112, 61, 4, 4, 4);
        DrawLine(p, 112, 61, 119, 65, 4, 4, 4);
        DrawLine(p, 109, 71, 103, 79, 4, 4, 4);

        // Snow motes & crisp header / time display
        for (var i = 0; i < 24; i++)
            SetPixel(p, (i * 47 + 19) % Width, (i * 29 + 7) % 95, 225, 228, 235);

        FillRect(p, 78, 16, 84, 2, 240, 244, 248);
        FillRect(p, 94, 23, 52, 1, 195, 200, 208);
        DrawDigit(p, 72, 30, 1);
        DrawDigit(p, 94, 30, 2);
        FillRect(p, 118, 40, 3, 3, 240, 244, 248);
        FillRect(p, 118, 50, 3, 3, 240, 244, 248);
        DrawDigit(p, 126, 30, 4);
        DrawDigit(p, 148, 30, 5);
    }

    private static void DrawInfinityRunner(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 10, 14, 12);
        const int vpX = Width / 2;
        const int vpY = 36;
        for (var s = 0; s < 3; s++)
        {
            DrawLine(p, 14 + s * 14, 18 + s * 8, 14 + s * 14, 52, 22, 163, 74);
            DrawLine(p, Width - 16 - s * 14, 18 + s * 8, Width - 16 - s * 14, 52, 22, 163, 74);
        }
        for (var i = -4; i <= 4; i++)
            DrawLine(p, vpX + i * 7, vpY, vpX + i * 34, Height - 1, 34, 197, 94);
        for (var y = vpY + 8; y < Height; y += 11)
            DrawLine(p, 18, y, Width - 18, y, 22, 163, 74);
        FillRect(p, vpX - 16, 62, 32, 5, 14, 165, 233);
        FillRect(p, vpX + 18, 48, 14, 7, 239, 68, 68);
        DrawGlowDot(p, vpX, 98, 14, 34, 197, 94);
        for (var dy = -10; dy <= 10; dy++)
            for (var dx = -10; dx <= 10; dx++)
                if (dx * dx + dy * dy <= 100)
                    SetPixel(p, vpX + dx, 98 + dy, 6, 12, 9);
        DrawLine(p, vpX - 9, 98, vpX + 9, 98, 34, 211, 94);
        DrawLine(p, vpX, 89, vpX, 107, 34, 211, 94);
    }

    private static void DrawRetroArcade(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 5, 6, 14);
        for (var i = 0; i < 30; i++)
            SetPixel(p, (i * 53 + 17) % Width, (i * 31 + 11) % Height, 180, 195, 220);

        for (var row = 0; row < 3; row++)
        {
            var (r, g, b) = row switch
            {
                0 => ((byte)34, (byte)197, (byte)94),
                1 => ((byte)244, (byte)63, (byte)94),
                _ => ((byte)56, (byte)189, (byte)248)
            };
            for (var col = 0; col < 7; col++)
                FillRect(p, 52 + col * 20, 22 + row * 16, 12, 8, r, g, b);
        }

        DrawLine(p, 120, 82, 120, 108, 250, 204, 21);
        FillRect(p, 112, 112, 16, 8, 248, 250, 252);
        FillRect(p, 118, 106, 4, 6, 244, 63, 94);
    }

    private static void DrawWhiteDragon(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 6, 15, 22);
        var prevX = 188;
        var prevY = 66;
        for (var i = 0; i < 18; i++)
        {
            var t = i / 17.0;
            var x = (int)(182 - i * 8);
            var y = (int)(68 + Math.Sin(i * 0.52) * 24);
            DrawLine(p, prevX, prevY, x, y, 185, 244, 246);
            var r = Math.Max(2, (int)(5 - t * 3));
            DrawGlowDot(p, x, y, r, 185, 244, 246);
            if (i is 3 or 8)
            {
                var scale = i == 3 ? 22 : 14;
                for (var f = -2; f <= 2; f++)
                {
                    DrawLine(p, x, y, x - 12 + f * 3, y - scale, 165, 238, 242);
                    DrawLine(p, x, y, x - 12 + f * 3, y + scale, 165, 238, 242);
                }
            }
            prevX = x;
            prevY = y;
        }
        DrawGlowDot(p, 188, 66, 4, 240, 252, 255);
    }

    private static void DrawGrandPiano(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 14, 10, 10);
        FillRect(p, 18, 42, 204, 62, 242, 240, 234);
        for (var i = 0; i < 12; i++)
        {
            var kx = 18 + i * 17;
            DrawLine(p, kx, 42, kx, 103, 180, 178, 172);
            if (i % 7 is 0 or 1 or 3 or 4 or 5)
                FillRect(p, kx + 11, 42, 10, 38, 18, 18, 22);
        }
        DrawGlowDot(p, 112, 34, 18, 250, 204, 21);
    }

    private static void DrawReactorCore(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 5, 11, 14);
        DrawGlowDot(p, Width / 2, Height / 2, 28, 249, 115, 22);
        DrawGlowDot(p, Width / 2, Height / 2, 14, 56, 189, 248);
        FillRect(p, 12, 12, 62, 14, 14, 48, 56);
        FillRect(p, 158, 96, 68, 24, 14, 48, 56);
    }

    private static void DrawHoliBurst(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 0, 0, 0);
        DrawGlowDot(p, 76, 58, 30, 236, 72, 153);
        DrawGlowDot(p, 122, 46, 26, 34, 211, 238);
        DrawGlowDot(p, 156, 82, 28, 250, 204, 21);
        DrawGlowDot(p, 96, 94, 22, 168, 85, 247);
    }

    private static void DrawReptileCursor(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 0, 0, 0);
        DrawLine(p, 48, 96, 168, 42, 245, 248, 255);
        for (var i = 0; i < 5; i++)
        {
            var x = 86 + i * 16;
            var y = 78 - i * 7;
            DrawLine(p, x, y, x - 12, y - 14, 220, 228, 240);
            DrawLine(p, x, y, x + 12, y + 14, 220, 228, 240);
        }
    }

    private static void DrawSilkStudio(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 0, 0, 0);
        for (var k = 0; k < 6; k++)
        {
            var a = k * Math.PI / 3.0;
            var x = (int)(Width / 2 + Math.Cos(a) * 42);
            var y = (int)(Height / 2 + Math.Sin(a) * 42);
            DrawGlowDot(p, x, y, 18, 96, 165, 250);
        }
    }

    private static void DrawSwarmBugs(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 0, 0, 0);
        (int X, int Y, byte R, byte G, byte B)[] bugs =
        [
            (48, 36, 102, 187, 255), (168, 42, 102, 187, 255),
            (118, 72, 204, 102, 102), (186, 98, 102, 204, 102), (66, 102, 102, 187, 255)
        ];
        foreach (var (x, y, r, g, b) in bugs)
        {
            DrawLine(p, x - 18, y + 8, x, y, r, g, b);
            FillRect(p, x - 3, y - 3, 6, 6, r, g, b);
        }
    }

    private static void DrawCyberDeck(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 10, 14, 24);
        FillRect(p, 24, 20, 192, 95, 18, 26, 44);
        FillRect(p, 30, 26, 72, 34, 30, 58, 138);
        FillRect(p, 108, 26, 40, 34, 15, 118, 110);
        FillRect(p, 154, 26, 56, 34, 76, 29, 149);
        FillRect(p, 30, 66, 56, 40, 51, 65, 85);
        FillRect(p, 92, 66, 42, 20, 133, 77, 14);
        FillRect(p, 140, 66, 70, 40, 124, 45, 18);
    }

    private static void DrawFluidInk(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 5, 7, 14);
        DrawGlowDot(p, 80, 66, 28, 56, 189, 248);
        DrawGlowDot(p, 132, 54, 26, 167, 139, 250);
        DrawGlowDot(p, 158, 86, 22, 244, 63, 94);
    }

    private static void DrawZenPond(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 4, 26, 38);
        DrawGlowDot(p, 72, 52, 16, 22, 101, 52);
        DrawGlowDot(p, 165, 88, 14, 22, 101, 52);
        DrawGlowDot(p, 118, 66, 7, 249, 115, 22);
        DrawGlowDot(p, 108, 70, 5, 255, 247, 237);
    }

    private static void DrawGravitySand(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 6, 8, 15);
        for (var y = 85; y < Height; y++)
            for (var x = 40; x < 140; x++)
                if (x + y > 170) SetPixel(p, x, y, 245, 198, 66);
        FillRect(p, 140, 102, 65, 33, 56, 189, 248);
        DrawGlowDot(p, 90, 58, 10, 249, 115, 22);
    }

    private static void DrawArcadePinball(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 6, 9, 20);
        for (var r = 0; r < 3; r++)
            for (var c = 0; c < 8; c++)
                FillRect(p, 24 + c * 24, 18 + r * 14, 20, 10, r == 0 ? (byte)244 : (byte)56, r == 1 ? (byte)204 : (byte)189, r == 2 ? (byte)248 : (byte)94);
        FillRect(p, 92, 114, 56, 6, 56, 189, 248);
        DrawGlowDot(p, 120, 82, 5, 250, 204, 21);
    }

    private static void DrawDigit(byte[] p, int x, int y, int d)
    {
        bool[] seg = d switch
        {
            1 => [false, false, true, false, false, true, false],
            2 => [true, false, true, true, true, false, true],
            4 => [false, true, true, true, false, true, false],
            5 => [true, true, false, true, false, true, true],
            _ => [true, true, true, false, true, true, true]
        };
        if (seg[0]) FillRect(p, x + 2, y, 14, 3, 240, 245, 255);
        if (seg[1]) FillRect(p, x, y + 2, 3, 15, 240, 245, 255);
        if (seg[2]) FillRect(p, x + 15, y + 2, 3, 15, 240, 245, 255);
        if (seg[3]) FillRect(p, x + 2, y + 17, 14, 3, 240, 245, 255);
        if (seg[4]) FillRect(p, x, y + 19, 3, 15, 240, 245, 255);
        if (seg[5]) FillRect(p, x + 15, y + 19, 3, 15, 240, 245, 255);
        if (seg[6]) FillRect(p, x + 2, y + 34, 14, 3, 240, 245, 255);
    }

    private static void FillRect(byte[] p, int rx, int ry, int rw, int rh, byte r, byte g, byte b)
    {
        for (var y = Math.Max(0, ry); y < Math.Min(Height, ry + rh); y++)
        {
            for (var x = Math.Max(0, rx); x < Math.Min(Width, rx + rw); x++)
                SetPixel(p, x, y, r, g, b);
        }
    }

    private static void DrawLine(byte[] p, int x0, int y0, int x1, int y1, byte r, byte g, byte b)
    {
        var steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        if (steps == 0) { SetPixel(p, x0, y0, r, g, b); return; }
        for (var i = 0; i <= steps; i++)
        {
            var x = x0 + (x1 - x0) * i / steps;
            var y = y0 + (y1 - y0) * i / steps;
            SetPixel(p, x, y, r, g, b);
        }
    }

    private static void DrawGlowDot(byte[] p, int cx, int cy, int rad, byte r, byte g, byte b)
    {
        for (var y = Math.Max(0, cy - rad); y <= Math.Min(Height - 1, cy + rad); y++)
        {
            for (var x = Math.Max(0, cx - rad); x <= Math.Min(Width - 1, cx + rad); x++)
            {
                var d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d > rad) continue;
                var a = Math.Pow(1.0 - d / rad, 1.8);
                var idx = (y * Width + x) * 4;
                p[idx] = (byte)Math.Min(255, p[idx] + b * a);
                p[idx + 1] = (byte)Math.Min(255, p[idx + 1] + g * a);
                p[idx + 2] = (byte)Math.Min(255, p[idx + 2] + r * a);
                p[idx + 3] = 255;
            }
        }
    }

    private static void SetPixel(byte[] p, int x, int y, byte r, byte g, byte b)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            return;
        var idx = (y * Width + x) * 4;
        p[idx] = b;
        p[idx + 1] = g;
        p[idx + 2] = r;
        p[idx + 3] = 255;
    }
}
