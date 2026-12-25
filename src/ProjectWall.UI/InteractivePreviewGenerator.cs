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
        var path = Path.Combine(thumbnailsDir, $"interactive_{presetId}_v2.png");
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
            case "preset_origami_mesh":
                DrawOrigamiMesh(pixels);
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
        const int horizon = 92;
        for (var y = 0; y < Height; y++)
        {
            var ny = y / (double)Height;
            var isWater = y >= horizon;
            var sampleY = isWater ? (horizon - (y - horizon)) / (double)Height : ny;
            for (var x = 0; x < Width; x++)
            {
                var nx = x / (double)Width;
                var band = 0.40 + 0.08 * Math.Sin(nx * 5.4) + 0.04 * Math.Cos(nx * 11.0);
                var dist = Math.Abs(sampleY - band);
                var curtain = Math.Exp(-dist * 14.0) * (0.6 + 0.4 * Math.Sin(nx * 24.0));
                var refl = isWater ? 0.55 : 1.0;
                var ridge = !isWater && y > horizon - 8 - (int)(4 * Math.Abs(Math.Sin(nx * 19.0)));
                if (ridge)
                {
                    SetPixel(p, x, y, 4, 8, 16);
                    continue;
                }
                var r = (byte)Math.Clamp((4 + curtain * 95) * refl, 0, 255);
                var g = (byte)Math.Clamp((12 + curtain * 235) * refl, 0, 255);
                var b = (byte)Math.Clamp((28 + curtain * 185) * refl, 0, 255);
                SetPixel(p, x, y, r, g, b);
            }
        }
    }

    private static void DrawCyberHorizon(byte[] p)
    {
        const int horizon = 64;
        for (var y = 0; y < horizon; y++)
        {
            var t = (double)y / horizon;
            var r = (byte)(10 + t * 22);
            var g = (byte)(14 + t * 28);
            var b = (byte)(36 + t * 65);
            FillRect(p, 0, y, Width, 1, r, g, b);
        }

        const int cx = Width / 2;
        const int cy = 44;
        const int rad = 22;
        for (var y = cy - rad; y <= cy + rad; y++)
        {
            if (y < 0 || y >= horizon) continue;
            if ((y / 4) % 2 == 1 && y > cy - 4) continue;
            for (var x = cx - rad; x <= cx + rad; x++)
            {
                var dx = x - cx;
                var dy = y - cy;
                if (dx * dx + dy * dy <= rad * rad)
                    SetPixel(p, x, y, 250, 204, 21);
            }
        }

        FillRect(p, 0, horizon, Width, Height - horizon, 8, 12, 28);
        for (var y = horizon; y < Height; y += 9)
            DrawLine(p, 0, y, Width - 1, y, 37, 99, 235);
        for (var i = -5; i <= 5; i++)
            DrawLine(p, cx + i * 8, horizon, cx + i * 44, Height - 1, 59, 130, 246);
    }

    private static void DrawMinimalClock(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 13, 18, 32);
        for (var y = 12; y < Height; y += 14)
        {
            for (var x = 12; x < Width; x += 14)
                SetPixel(p, x, y, 42, 58, 92);
        }

        // Clean geometric 7-segment style "12:45"
        DrawDigit(p, 62, 48, 1);
        DrawDigit(p, 84, 48, 2);
        FillRect(p, 114, 58, 4, 4, 250, 204, 21);
        FillRect(p, 114, 72, 4, 4, 250, 204, 21);
        DrawDigit(p, 128, 48, 4);
        DrawDigit(p, 154, 48, 5);
    }

    private static void DrawInfinityRunner(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 6, 12, 20);
        const int vpX = Width / 2;
        const int vpY = 36;
        for (var i = -4; i <= 4; i++)
            DrawLine(p, vpX + i * 8, vpY, vpX + i * 36, Height - 1, 34, 197, 94);
        for (var y = vpY + 8; y < Height; y += 12)
            DrawLine(p, 16, y, Width - 16, y, 22, 163, 74);
        DrawGlowDot(p, vpX, 96, 10, 74, 222, 128);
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
        FillRect(p, 0, 0, Width, Height, 0, 0, 0);
        for (var i = 0; i < 16; i++)
        {
            var t = i / 15.0;
            var x = (int)(185 - i * 9);
            var y = (int)(68 + Math.Sin(i * 0.55) * 24);
            var r = Math.Max(2, (int)(9 - t * 6));
            DrawGlowDot(p, x, y, r, 235, 242, 255);
        }
        DrawGlowDot(p, 189, 66, 3, 56, 189, 248);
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

    private static void DrawOrigamiMesh(byte[] p)
    {
        FillRect(p, 0, 0, Width, Height, 10, 13, 24);
        for (var y = 0; y < Height; y += 34)
            for (var x = 0; x < Width; x += 40)
                DrawLine(p, x, y, x + 40, y + 34, 56, 189, 248);
        DrawGlowDot(p, 120, 68, 22, 37, 99, 235);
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
