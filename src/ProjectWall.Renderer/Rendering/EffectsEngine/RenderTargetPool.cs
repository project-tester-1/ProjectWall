using Vortice.Direct3D11;
using Vortice.DXGI;

namespace ProjectWall.Renderer.Rendering;

internal sealed class RenderTargetPool : IDisposable
{
    private readonly ID3D11Device _device;
    private int _width;
    private int _height;

    public RenderTarget? Ping { get; private set; }
    public RenderTarget? Pong { get; private set; }
    public RenderTarget? HalfA { get; private set; }
    public RenderTarget? HalfB { get; private set; }

    public RenderTargetPool(ID3D11Device device)
    {
        _device = device;
    }

    public void EnsureSize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (Ping is not null && _width == width && _height == height)
            return;

        ReleaseTargets();
        _width = width;
        _height = height;

        Ping = CreateHdrTarget(width, height);
        Pong = CreateHdrTarget(width, height);
        HalfA = CreateHdrTarget(Math.Max(1, width / 2), Math.Max(1, height / 2));
        HalfB = CreateHdrTarget(Math.Max(1, width / 2), Math.Max(1, height / 2));
    }

    private RenderTarget CreateHdrTarget(int width, int height)
    {
        try
        {
            return CreateTargetWithFormat(width, height, Format.R11G11B10_Float);
        }
        catch
        {
            return CreateTargetWithFormat(width, height, Format.R16G16B16A16_Float);
        }
    }

    private RenderTarget CreateTargetWithFormat(int width, int height, Format format)
    {
        var desc = new Texture2DDescription
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = format,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource
        };
        var tex = _device.CreateTexture2D(desc);
        var rtv = _device.CreateRenderTargetView(tex);
        var srv = _device.CreateShaderResourceView(tex);
        return new RenderTarget(tex, rtv, srv, width, height);
    }

    public void ReleaseTargets()
    {
        Ping?.Dispose();
        Pong?.Dispose();
        HalfA?.Dispose();
        HalfB?.Dispose();
        Ping = null;
        Pong = null;
        HalfA = null;
        HalfB = null;
        _width = 0;
        _height = 0;
    }

    public void Dispose() => ReleaseTargets();

    internal sealed class RenderTarget : IDisposable
    {
        public ID3D11Texture2D Texture { get; }
        public ID3D11RenderTargetView Rtv { get; }
        public ID3D11ShaderResourceView Srv { get; }
        public int Width { get; }
        public int Height { get; }

        public RenderTarget(ID3D11Texture2D texture, ID3D11RenderTargetView rtv, ID3D11ShaderResourceView srv, int width, int height)
        {
            Texture = texture;
            Rtv = rtv;
            Srv = srv;
            Width = width;
            Height = height;
        }

        public void Dispose()
        {
            Srv.Dispose();
            Rtv.Dispose();
            Texture.Dispose();
        }
    }
}
