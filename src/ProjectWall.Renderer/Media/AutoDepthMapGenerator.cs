using System.Security.Cryptography;
using System.Text;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;

namespace ProjectWall.Renderer.Media;

internal static class AutoDepthMapGenerator
{
    public const int MaxDepthWidth = 512;

    public static (byte[] DepthR8, int Width, int Height) GetOrCreateDepthMap(
        AppPaths paths,
        string sourceImagePath,
        string? sourceEntryId = null,
        string? customDepthMapPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customDepthMapPath) &&
            File.Exists(customDepthMapPath) &&
            WallpaperValidator.ValidateFile(customDepthMapPath).IsValid)
        {
            if (TryLoadGrayscaleImage(customDepthMapPath, out var customData, out var cw, out var ch))
                return (customData, cw, ch);
        }

        var cacheKey = !string.IsNullOrWhiteSpace(sourceEntryId)
            ? sourceEntryId
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(sourceImagePath).ToLowerInvariant())))[..16];
        var cachePath = Path.Combine(paths.ThumbnailsDir, $"{cacheKey}_depth.png");

        if (File.Exists(cachePath) && TryLoadGrayscaleImage(cachePath, out var cachedData, out var w, out var h))
            return (cachedData, w, h);

        using var decoder = new StaticImageDecoder(sourceImagePath);
        if (!decoder.TryReadNextFrame(out var frame))
            throw new InvalidOperationException("Failed to decode source image for depth generation.");

        var (depth, dw, dh) = GenerateFromBgra(frame.BgraPixels, frame.Width, frame.Height);
        SaveGrayscalePng(cachePath, depth, dw, dh);
        return (depth, dw, dh);
    }

    internal static (byte[] DepthR8, int Width, int Height) GenerateFromBgra(byte[] bgra, int srcWidth, int srcHeight)
    {
        var dstW = Math.Clamp(srcWidth, 1, MaxDepthWidth);
        var dstH = Math.Max(1, (int)Math.Round((double)srcHeight * dstW / Math.Max(1, srcWidth)));

        var luma = new float[dstW * dstH];
        for (var y = 0; y < dstH; y++)
        {
            var sy = Math.Min(srcHeight - 1, (int)((long)y * srcHeight / dstH));
            for (var x = 0; x < dstW; x++)
            {
                var sx = Math.Min(srcWidth - 1, (int)((long)x * srcWidth / dstW));
                var idx = (sy * srcWidth + sx) * 4;
                var b = bgra[idx] / 255f;
                var g = bgra[idx + 1] / 255f;
                var r = bgra[idx + 2] / 255f;
                luma[y * dstW + x] = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            }
        }

        var combined = new float[dstW * dstH];
        for (var y = 0; y < dstH; y++)
        {
            var ym = Math.Max(0, y - 1);
            var yp = Math.Min(dstH - 1, y + 1);
            var verticalPerspective = 0.16f + 0.68f * ((float)y / Math.Max(1, dstH - 1));

            for (var x = 0; x < dstW; x++)
            {
                var xm = Math.Max(0, x - 1);
                var xp = Math.Min(dstW - 1, x + 1);

                var gx = -luma[ym * dstW + xm] + luma[ym * dstW + xp]
                       - 2f * luma[y * dstW + xm] + 2f * luma[y * dstW + xp]
                       - luma[yp * dstW + xm] + luma[yp * dstW + xp];

                var gy = -luma[ym * dstW + xm] - 2f * luma[ym * dstW + x] - luma[ym * dstW + xp]
                       + luma[yp * dstW + xm] + 2f * luma[yp * dstW + x] + luma[yp * dstW + xp];

                var edge = Math.Clamp(MathF.Sqrt(gx * gx + gy * gy) * 1.35f, 0f, 1f);
                combined[y * dstW + x] = Math.Clamp(verticalPerspective * 0.62f + edge * 0.38f, 0f, 1f);
            }
        }

        // Two-pass separable box blur approximates a smooth Gaussian depth field without tearing.
        var temp = new float[dstW * dstH];
        BoxBlurHorizontal(combined, temp, dstW, dstH, 6);
        BoxBlurVertical(temp, combined, dstW, dstH, 6);
        BoxBlurHorizontal(combined, temp, dstW, dstH, 6);
        BoxBlurVertical(temp, combined, dstW, dstH, 6);

        var result = new byte[dstW * dstH];
        for (var i = 0; i < result.Length; i++)
            result[i] = (byte)Math.Clamp((int)(combined[i] * 255f), 0, 255);

        return (result, dstW, dstH);
    }

    private static void BoxBlurHorizontal(float[] src, float[] dst, int w, int h, int radius)
    {
        var window = radius * 2 + 1;
        for (var y = 0; y < h; y++)
        {
            var row = y * w;
            float sum = 0;
            for (var i = -radius; i <= radius; i++)
                sum += src[row + Math.Clamp(i, 0, w - 1)];

            for (var x = 0; x < w; x++)
            {
                dst[row + x] = sum / window;
                var removeIdx = Math.Clamp(x - radius, 0, w - 1);
                var addIdx = Math.Clamp(x + radius + 1, 0, w - 1);
                sum += src[row + addIdx] - src[row + removeIdx];
            }
        }
    }

    private static void BoxBlurVertical(float[] src, float[] dst, int w, int h, int radius)
    {
        var window = radius * 2 + 1;
        for (var x = 0; x < w; x++)
        {
            float sum = 0;
            for (var i = -radius; i <= radius; i++)
                sum += src[Math.Clamp(i, 0, h - 1) * w + x];

            for (var y = 0; y < h; y++)
            {
                dst[y * w + x] = sum / window;
                var removeIdx = Math.Clamp(y - radius, 0, h - 1);
                var addIdx = Math.Clamp(y + radius + 1, 0, h - 1);
                sum += src[addIdx * w + x] - src[removeIdx * w + x];
            }
        }
    }

    private static bool TryLoadGrayscaleImage(string filePath, out byte[] data, out int width, out int height)
    {
        data = [];
        width = 0;
        height = 0;
        try
        {
            (data, width, height) = WicImageHelper.DecodeFirstFrameGray8(filePath);
            return data.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private static void SaveGrayscalePng(string filePath, byte[] grayBytes, int width, int height)
    {
        try
        {
            WicImageHelper.SaveGray8Png(filePath, grayBytes, width, height);
        }
        catch
        {
        }
    }
}
