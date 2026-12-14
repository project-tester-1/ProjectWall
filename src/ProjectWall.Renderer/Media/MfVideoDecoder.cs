using System.Diagnostics;
using System.Runtime.InteropServices;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
using Vortice.MediaFoundation;

namespace ProjectWall.Renderer.Media;

internal sealed class MfVideoDecoder : IMediaDecoder
{
    private static readonly Guid MfReadwriteEnableHardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0");
    private static readonly Lock MfInitLock = new();
    private static bool _mfStarted;
    private static bool _mfProcessExitHooked;
    private readonly IMFSourceReader _reader;
    private byte[] _frameBuffer;
    private bool _disposed;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public bool IsStatic => false;
    public TimeSpan FrameDuration { get; }

    public MfVideoDecoder(string filePath)
    {
        EnsureMfStarted();

        try
        {
            _reader = CreateReader(filePath, enableHardware: true);
        }
        catch (Exception ex)
        {
            LogHardwareFallback(ex);
            // Fall back to software transforms if the GPU MFT rejects this stream/resolution.
            _reader = CreateReader(filePath, enableHardware: false);
        }

        using var actualType = _reader.GetCurrentMediaType(SourceReaderIndex.FirstVideoStream);
        MediaFactory.MFGetAttributeSize(actualType, MediaTypeAttributeKeys.FrameSize, out var w, out var h);
        Width = Math.Max(1, (int)w);
        Height = Math.Max(1, (int)h);
        _frameBuffer = new byte[Width * 4 * Height];

        var fps = 30.0;
        if (MediaFactory.MFGetAttributeRatio(actualType, MediaTypeAttributeKeys.FrameRate, out var num, out var den).Success && den > 0)
            fps = (double)num / den;

        FrameDuration = TimeSpan.FromSeconds(1.0 / Math.Clamp(fps, 1.0, 120.0));
    }

    private static IMFSourceReader CreateReader(string filePath, bool enableHardware)
    {
        using var attrs = MediaFactory.MFCreateAttributes(2);
        attrs.Set(SourceReaderAttributeKeys.EnableVideoProcessing, true);
        if (enableHardware)
            attrs.Set(MfReadwriteEnableHardwareTransforms, 1u);

        var reader = MediaFactory.MFCreateSourceReaderFromURL(filePath, attrs);
        try
        {
            using var outputType = MediaFactory.MFCreateMediaType();
            outputType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            outputType.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.Rgb32);
            reader.SetCurrentMediaType(SourceReaderIndex.FirstVideoStream, outputType);
            return reader;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    public bool TryReadNextFrame(out DecodedFrame frame)
    {
        frame = default;
        if (_disposed)
            return false;

        for (var attempt = 0; attempt < 8; attempt++)
        {
            using var sample = _reader.ReadSample(
                SourceReaderIndex.FirstVideoStream,
                SourceReaderControlFlag.None,
                out _,
                out var flags,
                out var timestamp100Ns);

            if (flags.HasFlag(SourceReaderFlag.EndOfStream))
                return false;

            if (flags.HasFlag(SourceReaderFlag.CurrentMediaTypeChanged))
            {
                using var updatedType = _reader.GetCurrentMediaType(SourceReaderIndex.FirstVideoStream);
                MediaFactory.MFGetAttributeSize(updatedType, MediaTypeAttributeKeys.FrameSize, out var w, out var h);
                if (w > 0 && h > 0)
                {
                    Width = (int)w;
                    Height = (int)h;
                    var required = Width * 4 * Height;
                    if (_frameBuffer.Length != required)
                        _frameBuffer = new byte[required];
                }
            }

            if (sample is null)
                continue;

            using var buffer = sample.ConvertToContiguousBuffer();
            buffer.Lock(out var ptr, out _, out var currentLength);
            try
            {
                var stride = Width * 4;
                var expectedBytes = _frameBuffer.Length;
                var copyLen = Math.Min(expectedBytes, currentLength);
                Marshal.Copy(ptr, _frameBuffer, 0, copyLen);

                frame = new DecodedFrame(
                    _frameBuffer,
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

        return false;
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
    }

    private static void EnsureMfStarted()
    {
        lock (MfInitLock)
        {
            if (_mfStarted)
                return;

            MediaFactory.MFStartup();
            _mfStarted = true;

            if (!_mfProcessExitHooked)
            {
                _mfProcessExitHooked = true;
                AppDomain.CurrentDomain.ProcessExit += (_, _) => ShutdownMf();
            }
        }
    }

    private static void ShutdownMf()
    {
        lock (MfInitLock)
        {
            if (!_mfStarted)
                return;

            _mfStarted = false;
            try
            {
                MediaFactory.MFShutdown();
            }
            catch
            {
            }
        }
    }

    private static void LogHardwareFallback(Exception ex)
    {
        var msg = $"{DateTimeOffset.UtcNow:O} Hardware transform fallback ({ex.GetType().Name}): {ex.Message}";
        Trace.TraceWarning(msg);
        try
        {
            var paths = new AppPaths();
            paths.EnsureDirectoriesExist();
            File.AppendAllText(Path.Combine(paths.LogsDir, "renderer_media.log"), msg + Environment.NewLine);
        }
        catch
        {
        }
    }
}
