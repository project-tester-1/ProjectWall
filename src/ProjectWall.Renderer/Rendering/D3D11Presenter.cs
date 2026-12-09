using ProjectWall.Core.Media;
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
    private ID3D11RenderTargetView _renderTargetView;
    private ID3D11Texture2D? _stagingTexture;
    private int _frameWidth;
    private int _frameHeight;
    private int _targetWidth;
    private int _targetHeight;

    public D3D11Presenter(IntPtr hwnd, int width, int height)
    {
        _targetWidth = Math.Max(1, width);
        _targetHeight = Math.Max(1, height);

        D3D11.D3D11CreateDevice(
            null,
            DriverType.Hardware,
            DeviceCreationFlags.BgraSupport,
            [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0],
            out _device!,
            out _context!).CheckError();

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

    public unsafe void PresentFrame(in DecodedFrame frame)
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

        // Copy centered or clipped region when frame matches, or let swapchain scale if matched.
        if (_frameWidth == _targetWidth && _frameHeight == _targetHeight)
        {
            _context.CopyResource(backBuffer, _stagingTexture!);
        }
        else
        {
            var copyW = (uint)Math.Min(_frameWidth, _targetWidth);
            var copyH = (uint)Math.Min(_frameHeight, _targetHeight);
            _context.CopySubresourceRegion(backBuffer, 0, 0, 0, 0, _stagingTexture!, 0, new Box(0, 0, 0, (int)copyW, (int)copyH, 1));
        }

        _swapChain.Present(1, PresentFlags.None);
    }

    public void Resize(int width, int height)
    {
        _targetWidth = Math.Max(1, width);
        _targetHeight = Math.Max(1, height);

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
            BindFlags = BindFlags.ShaderResource
        };

        _stagingTexture = _device.CreateTexture2D(desc);
    }

    public void Dispose()
    {
        _stagingTexture?.Dispose();
        _renderTargetView.Dispose();
        _swapChain.Dispose();
        _context.Dispose();
        _device.Dispose();
    }
}
