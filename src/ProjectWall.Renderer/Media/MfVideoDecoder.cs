using System.Runtime.InteropServices;
using ProjectWall.Core.Media;
using Vortice.MediaFoundation;

namespace ProjectWall.Renderer.Media;

internal sealed class MfVideoDecoder : IMediaDecoder
{
    private static readonly Guid MfReadwriteEnableHardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0");
    private readonly IMFSourceReader _reader;
    private bool _disposed;

    public int Width { get; }
    public int Height { get; }
    public bool IsStatic => false;
    public TimeSpan FrameDuration { get; }

    public MfVideoDecoder(string filePath)
    {
        MediaFactory.MFStartup();

        using var attrs = MediaFactory.MFCreateAttributes(2);
        attrs.Set(SourceReaderAttributeKeys.EnableVideoProcessing, true);
        attrs.Set(MfReadwriteEnableHardwareTransforms, 1u);

        _reader = MediaFactory.MFCreateSourceReaderFromURL(filePath, attrs);

        using var outputType = MediaFactory.MFCreateMediaType();
        outputType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
        outputType.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.Rgb32);
        _reader.SetCurrentMediaType(SourceReaderIndex.FirstVideoStream, outputType);

        using var actualType = _reader.GetCurrentMediaType(SourceReaderIndex.FirstVideoStream);
        MediaFactory.MFGetAttributeSize(actualType, MediaTypeAttributeKeys.FrameSize, out var w, out var h);
        Width = (int)w;
        Height = (int)h;

        var fps = 30.0;
        if (MediaFactory.MFGetAttributeRatio(actualType, MediaTypeAttributeKeys.FrameRate, out var num, out var den).Success && den > 0)
            fps = (double)num / den;

        FrameDuration = TimeSpan.FromSeconds(1.0 / Math.Clamp(fps, 1.0, 120.0));
    }

    public bool TryReadNextFrame(out DecodedFrame frame)
    {
        frame = default;
        if (_disposed)
            return false;

        using var sample = _reader.ReadSample(
            SourceReaderIndex.FirstVideoStream,
            SourceReaderControlFlag.None,
            out _,
            out var flags,
            out var timestamp100Ns);

        if (flags.HasFlag(SourceReaderFlag.EndOfStream) || sample is null)
            return false;

        using var buffer = sample.ConvertToContiguousBuffer();
        buffer.Lock(out var ptr, out _, out var currentLength);
        try
        {
            var stride = Width * 4;
            var expectedBytes = stride * Height;
            var copyLen = Math.Min(expectedBytes, currentLength);
            var pixels = new byte[expectedBytes];
            Marshal.Copy(ptr, pixels, 0, copyLen);

            frame = new DecodedFrame(
                pixels,
                Width,
                Height,
                stride,
                TimeSpan.FromTicks(timestamp100Ns));
            return true;
        }
        finally
        {
            buffer.Unlock();
        }
    }

    public void SeekToStart()
    {
        if (!_disposed)
            _reader.SetCurrentPosition(0);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _reader.Dispose();
        MediaFactory.MFShutdown();
    }
}
