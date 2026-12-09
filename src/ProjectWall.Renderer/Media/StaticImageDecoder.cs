using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ProjectWall.Core.Media;

namespace ProjectWall.Renderer.Media;

internal sealed class StaticImageDecoder : IMediaDecoder
{
    private readonly DecodedFrame _frame;
    private bool _delivered;

    public int Width { get; }
    public int Height { get; }
    public bool IsStatic => true;
    public TimeSpan FrameDuration => TimeSpan.FromSeconds(1);

    public StaticImageDecoder(string filePath)
    {
        using var source = new Bitmap(filePath);
        using var converted = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(converted))
        {
            g.DrawImage(source, 0, 0, source.Width, source.Height);
        }

        Width = converted.Width;
        Height = converted.Height;

        var rect = new Rectangle(0, 0, Width, Height);
        var data = converted.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var stride = Math.Abs(data.Stride);
            var buffer = new byte[stride * Height];
            Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);
            _frame = new DecodedFrame(buffer, Width, Height, stride, TimeSpan.Zero);
        }
        finally
        {
            converted.UnlockBits(data);
        }
    }

    public bool TryReadNextFrame(out DecodedFrame frame)
    {
        if (_delivered)
        {
            frame = default;
            return false;
        }

        _delivered = true;
        frame = _frame;
        return true;
    }

    public void SeekToStart() => _delivered = false;

    public void Dispose()
    {
    }
}
