using System.Diagnostics;
using ProjectWall.Core.Media;

namespace ProjectWall.Renderer.Media;

internal sealed class AnimatedImageDecoder : IMediaDecoder
{
    private readonly List<AnimationFrame> _frames = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly int _minDelayMs;
    private int _currentIndex;
    private long _nextFrameAtMs;
    private bool _loopCompleted;

    public int Width { get; }
    public int Height { get; }
    public bool IsStatic => false;
    public TimeSpan FrameDuration { get; }

    public AnimatedImageDecoder(string filePath, int fpsCap = 30)
    {
        _minDelayMs = Math.Max(16, 1000 / Math.Clamp(fpsCap, 5, 120));

        var rawFrames = WicImageHelper.DecodeAllFramesBgra32(filePath);
        if (rawFrames.Count == 0)
            throw new InvalidOperationException("Animated image contains no frames.");

        Width = Math.Max(1, rawFrames[0].Width);
        Height = Math.Max(1, rawFrames[0].Height);
        var stride = Width * 4;
        var canvas = new byte[stride * Height];
        byte[]? previousCanvas = null;

        for (var i = 0; i < rawFrames.Count; i++)
        {
            var rawFrame = rawFrames[i];
            if (rawFrame.Disposal == 3)
                previousCanvas = (byte[])canvas.Clone();

            CompositeBgra(canvas, Width, Height, rawFrame.BgraPixels, rawFrame.Width, rawFrame.Height, rawFrame.Left, rawFrame.Top);
            _frames.Add(new AnimationFrame((byte[])canvas.Clone(), Math.Max(_minDelayMs, rawFrame.DelayMs)));

            if (rawFrame.Disposal == 2)
                ClearRect(canvas, Width, Height, rawFrame.Left, rawFrame.Top, rawFrame.Width, rawFrame.Height);
            else if (rawFrame.Disposal == 3 && previousCanvas is not null)
                Buffer.BlockCopy(previousCanvas, 0, canvas, 0, canvas.Length);
        }

        var avgDelay = _frames.Count > 0 ? _frames.Average(f => f.DelayMs) : _minDelayMs;
        FrameDuration = TimeSpan.FromMilliseconds(Math.Max(_minDelayMs, avgDelay));
        _nextFrameAtMs = 0;
    }

    public bool TryReadNextFrame(out DecodedFrame frame)
    {
        if (_frames.Count == 0 || _loopCompleted)
        {
            frame = default;
            return false;
        }

        var nowMs = _clock.ElapsedMilliseconds;
        if (_currentIndex > 0 && nowMs < _nextFrameAtMs)
        {
            var hold = _frames[_currentIndex - 1];
            frame = new DecodedFrame(hold.BgraPixels, Width, Height, Width * 4, TimeSpan.FromMilliseconds(nowMs));
            return true;
        }

        var current = _frames[_currentIndex];
        frame = new DecodedFrame(current.BgraPixels, Width, Height, Width * 4, TimeSpan.FromMilliseconds(nowMs));
        _nextFrameAtMs = nowMs + current.DelayMs;

        _currentIndex++;
        if (_currentIndex >= _frames.Count)
            _loopCompleted = true;

        return true;
    }

    public void SeekToStart()
    {
        _currentIndex = 0;
        _loopCompleted = false;
        _nextFrameAtMs = _clock.ElapsedMilliseconds;
    }

    public void Dispose() => _frames.Clear();

    private static void CompositeBgra(byte[] dst, int dstW, int dstH, byte[] src, int srcW, int srcH, int offsetX, int offsetY)
    {
        for (var y = 0; y < srcH; y++)
        {
            var dy = offsetY + y;
            if (dy < 0 || dy >= dstH)
                continue;

            for (var x = 0; x < srcW; x++)
            {
                var dx = offsetX + x;
                if (dx < 0 || dx >= dstW)
                    continue;

                var si = (y * srcW + x) * 4;
                var a = src[si + 3];
                if (a == 0)
                    continue;

                var di = (dy * dstW + dx) * 4;
                if (a == 255)
                {
                    dst[di] = src[si];
                    dst[di + 1] = src[si + 1];
                    dst[di + 2] = src[si + 2];
                    dst[di + 3] = 255;
                }
                else
                {
                    var invA = 255 - a;
                    dst[di] = (byte)((src[si] * a + dst[di] * invA) / 255);
                    dst[di + 1] = (byte)((src[si + 1] * a + dst[di + 1] * invA) / 255);
                    dst[di + 2] = (byte)((src[si + 2] * a + dst[di + 2] * invA) / 255);
                    dst[di + 3] = 255;
                }
            }
        }
    }

    private static void ClearRect(byte[] dst, int dstW, int dstH, int offsetX, int offsetY, int w, int h)
    {
        for (var y = 0; y < h; y++)
        {
            var dy = offsetY + y;
            if (dy < 0 || dy >= dstH)
                continue;

            var startX = Math.Max(0, offsetX);
            var endX = Math.Min(dstW, offsetX + w);
            if (endX <= startX)
                continue;

            Array.Clear(dst, (dy * dstW + startX) * 4, (endX - startX) * 4);
        }
    }

    private sealed record AnimationFrame(byte[] BgraPixels, int DelayMs);
}
