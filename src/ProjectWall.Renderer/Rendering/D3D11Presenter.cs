using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class D3D11Presenter : IDisposable
{
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly IDXGISwapChain1 _swapChain;
    private readonly ID3D11VideoDevice? _videoDevice;
    private readonly ID3D11VideoContext? _videoContext;
    private ID3D11RenderTargetView _renderTargetView;
    private ID3D11Texture2D? _stagingTexture;
    private ID3D11VideoProcessorEnumerator? _vpEnum;
    private ID3D11VideoProcessor? _videoProcessor;
    private int _frameWidth;
    private int _frameHeight;
    private int _targetWidth;
    private int _targetHeight;

    public WallpaperFitMode FitMode { get; set; } = WallpaperFitMode.Fill;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    internal ID3D11Device Device => _device;
    internal ID3D11DeviceContext Context => _context;
    internal IDXGISwapChain1 SwapChain => _swapChain;
    internal ID3D11RenderTargetView RenderTargetView => _renderTargetView;
    internal int TargetWidth => _targetWidth;
    internal int TargetHeight => _targetHeight;

    public D3D11Presenter(IntPtr hwnd, int width, int height)
    {
        _targetWidth = Math.Max(1, width);
        _targetHeight = Math.Max(1, height);

        D3D11.D3D11CreateDevice(
            null,
            DriverType.Hardware,
            DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport,
            [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0],
            out _device!,
            out _context!).CheckError();

        _videoDevice = _device.QueryInterfaceOrNull<ID3D11VideoDevice>();
        _videoContext = _context.QueryInterfaceOrNull<ID3D11VideoContext>();

        using var dxgiDevice = _device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgiDevice.GetAdapter();
        using var factory = adapter.GetParent<IDXGIFactory2>();

        var swapDesc = new SwapChainDescription1
        {
            Width = (uint)_targetWidth,
            Height = (uint)_targetHeight,
            Format = Format.B8G8R8A8_UNorm,
            BufferCount = 2,
            BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0),
            SwapEffect = SwapEffect.FlipDiscard,
            Scaling = Scaling.Stretch
        };

        _swapChain = factory.CreateSwapChainForHwnd(_device, hwnd, swapDesc);
        _renderTargetView = CreateRenderTargetView();
    }

    public unsafe void PresentFrame(in DecodedFrame frame, bool syncVBlank = true)
    {
        if (frame.Width <= 0 || frame.Height <= 0 || frame.BgraPixels.Length == 0)
            return;

        EnsureFrameTexture(frame.Width, frame.Height);

        fixed (byte* pPixels = frame.BgraPixels)
        {
            _context.UpdateSubresource(_stagingTexture!, 0, null, (IntPtr)pPixels, (uint)frame.Stride, 0);
        }

        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _context.ClearRenderTargetView(_renderTargetView, new Color4(0, 0, 0, 1));

        if (_frameWidth == _targetWidth && _frameHeight == _targetHeight && FitMode != WallpaperFitMode.Center && Math.Abs(OffsetX) < 1e-3 && Math.Abs(OffsetY) < 1e-3)
        {
            _context.CopyResource(backBuffer, _stagingTexture!);
        }
        else if (!TryVideoProcessorScale(backBuffer))
        {
            var copyW = Math.Min(_frameWidth, _targetWidth);
            var copyH = Math.Min(_frameHeight, _targetHeight);
            _context.CopySubresourceRegion(backBuffer, 0, 0, 0, 0, _stagingTexture!, 0, new Box(0, 0, 0, copyW, copyH, 1));
        }

        _swapChain.Present(syncVBlank ? 1u : 0u, PresentFlags.None);
    }

    private bool TryVideoProcessorScale(ID3D11Texture2D backBuffer)
    {
        if (_videoDevice is null || _videoContext is null || _stagingTexture is null)
            return false;

        try
        {
            EnsureVideoProcessor();
            if (_vpEnum is null || _videoProcessor is null)
                return false;

            var inputDesc = new VideoProcessorInputViewDescription
            {
                FourCC = 0,
                ViewDimension = VideoProcessorInputViewDimension.Texture2D,
                Texture2D = new Texture2DVideoProcessorInputView { MipSlice = 0, ArraySlice = 0 }
            };
            var outputDesc = new VideoProcessorOutputViewDescription
            {
                ViewDimension = VideoProcessorOutputViewDimension.Texture2D,
                Texture2D = new Texture2DVideoProcessorOutputView { MipSlice = 0 }
            };

            using var inputView = _videoDevice.CreateVideoProcessorInputView(_stagingTexture, _vpEnum, inputDesc);
            using var outputView = _videoDevice.CreateVideoProcessorOutputView(backBuffer, _vpEnum, outputDesc);

            var (srcRect, dstRect) = ComputeFitRects(_frameWidth, _frameHeight, _targetWidth, _targetHeight, FitMode, OffsetX, OffsetY);
            _videoContext.VideoProcessorSetStreamSourceRect(_videoProcessor, 0, true, new Vortice.RawRect(srcRect.Left, srcRect.Top, srcRect.Right, srcRect.Bottom));
            _videoContext.VideoProcessorSetStreamDestRect(_videoProcessor, 0, true, new Vortice.RawRect(dstRect.Left, dstRect.Top, dstRect.Right, dstRect.Bottom));
            _videoContext.VideoProcessorSetOutputTargetRect(_videoProcessor, true, new Vortice.RawRect(0, 0, _targetWidth, _targetHeight));

            var stream = new VideoProcessorStream
            {
                Enable = true,
                InputSurface = inputView
            };
            _videoContext.VideoProcessorBlt(_videoProcessor, outputView, 0, 1, [stream]);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static (Rectangle Src, Rectangle Dst) ComputeFitRects(int srcW, int srcH, int dstW, int dstH, WallpaperFitMode mode, double offsetX = 0.0, double offsetY = 0.0)
    {
        var ox = Math.Clamp(offsetX, -1.0, 1.0);
        var oy = Math.Clamp(offsetY, -1.0, 1.0);

        switch (mode)
        {
            case WallpaperFitMode.Stretch:
                return (new Rectangle(0, 0, srcW, srcH), new Rectangle(0, 0, dstW, dstH));

            case WallpaperFitMode.Center:
                var cw = Math.Min(srcW, dstW);
                var ch = Math.Min(srcH, dstH);
                var maxSx = Math.Max(0, srcW - cw);
                var maxSy = Math.Max(0, srcH - ch);
                var maxDx = Math.Max(0, dstW - cw);
                var maxDy = Math.Max(0, dstH - ch);
                var sx = (int)Math.Round(maxSx * (0.5 + ox * 0.5));
                var sy = (int)Math.Round(maxSy * (0.5 + oy * 0.5));
                var dx = (int)Math.Round(maxDx * (0.5 + ox * 0.5));
                var dy = (int)Math.Round(maxDy * (0.5 + oy * 0.5));
                return (new Rectangle(sx, sy, cw, ch), new Rectangle(dx, dy, cw, ch));

            case WallpaperFitMode.Fit:
                var fitScale = Math.Min((double)dstW / srcW, (double)dstH / srcH);
                var fw = Math.Max(1, (int)Math.Round(srcW * fitScale));
                var fh = Math.Max(1, (int)Math.Round(srcH * fitScale));
                var fdx = (int)Math.Round(Math.Max(0, dstW - fw) * (0.5 + ox * 0.5));
                var fdy = (int)Math.Round(Math.Max(0, dstH - fh) * (0.5 + oy * 0.5));
                return (new Rectangle(0, 0, srcW, srcH), new Rectangle(fdx, fdy, fw, fh));

            default: // Fill / Span: crop source to match target aspect ratio with optional pan offset
                var srcAspect = (double)srcW / srcH;
                var dstAspect = (double)dstW / dstH;
                if (srcAspect > dstAspect)
                {
                    var cropW = Math.Max(1, (int)Math.Round(srcH * dstAspect));
                    var panX = (int)Math.Round(Math.Max(0, srcW - cropW) * (0.5 + ox * 0.5));
                    return (new Rectangle(panX, 0, cropW, srcH), new Rectangle(0, 0, dstW, dstH));
                }
                else
                {
                    var cropH = Math.Max(1, (int)Math.Round(srcW / dstAspect));
                    var panY = (int)Math.Round(Math.Max(0, srcH - cropH) * (0.5 + oy * 0.5));
                    return (new Rectangle(0, panY, srcW, cropH), new Rectangle(0, 0, dstW, dstH));
                }
        }
    }

    private void EnsureVideoProcessor()
    {
        if (_videoDevice is null || (_vpEnum is not null && _videoProcessor is not null))
            return;

        var contentDesc = new VideoProcessorContentDescription
        {
            InputFrameFormat = VideoFrameFormat.Progressive,
            InputWidth = (uint)_frameWidth,
            InputHeight = (uint)_frameHeight,
            OutputWidth = (uint)_targetWidth,
            OutputHeight = (uint)_targetHeight,
            Usage = VideoUsage.PlaybackNormal
        };

        _vpEnum = _videoDevice.CreateVideoProcessorEnumerator(contentDesc);
        _videoProcessor = _videoDevice.CreateVideoProcessor(_vpEnum, 0);
    }

    public void Resize(int width, int height)
    {
        _targetWidth = Math.Max(1, width);
        _targetHeight = Math.Max(1, height);

        _videoProcessor?.Dispose();
        _videoProcessor = null;
        _vpEnum?.Dispose();
        _vpEnum = null;

        _renderTargetView.Dispose();
        _swapChain.ResizeBuffers(2, (uint)_targetWidth, (uint)_targetHeight, Format.B8G8R8A8_UNorm, SwapChainFlags.None);
        _renderTargetView = CreateRenderTargetView();
    }

    private ID3D11RenderTargetView CreateRenderTargetView()
    {
        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        return _device.CreateRenderTargetView(backBuffer);
    }

    private void EnsureFrameTexture(int width, int height)
    {
        if (_stagingTexture is not null && _frameWidth == width && _frameHeight == height)
            return;

        _stagingTexture?.Dispose();
        _videoProcessor?.Dispose();
        _videoProcessor = null;
        _vpEnum?.Dispose();
        _vpEnum = null;

        _frameWidth = width;
        _frameHeight = height;

        var desc = new Texture2DDescription
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget
        };

        _stagingTexture = _device.CreateTexture2D(desc);
    }

    public void ReleaseStagingTexture()
    {
        _stagingTexture?.Dispose();
        _stagingTexture = null;
        _videoProcessor?.Dispose();
        _videoProcessor = null;
        _vpEnum?.Dispose();
        _vpEnum = null;
        _frameWidth = 0;
        _frameHeight = 0;
    }

    public void Dispose()
    {
        _videoProcessor?.Dispose();
        _vpEnum?.Dispose();
        _stagingTexture?.Dispose();
        _renderTargetView.Dispose();
        _swapChain.Dispose();
        _videoContext?.Dispose();
        _videoDevice?.Dispose();
        _context.Dispose();
        _device.Dispose();
    }
}
