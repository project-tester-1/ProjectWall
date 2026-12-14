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
        var (buffer, width, height) = WicImageHelper.DecodeFirstFrameBgra32(filePath);
        Width = width;
        Height = height;
        _frame = new DecodedFrame(buffer, Width, Height, Width * 4, TimeSpan.Zero);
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
