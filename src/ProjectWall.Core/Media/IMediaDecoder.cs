namespace ProjectWall.Core.Media;

public readonly record struct DecodedFrame(
    byte[] BgraPixels,
    int Width,
    int Height,
    int Stride,
    TimeSpan Timestamp);

public interface IMediaDecoder : IDisposable
{
    int Width { get; }
    int Height { get; }
    bool IsStatic { get; }
    TimeSpan FrameDuration { get; }
    bool TryReadNextFrame(out DecodedFrame frame);
    void SeekToStart();
}
