using ProjectWall.Core.Media;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Media;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace ProjectWall.Renderer.Rendering.EffectsEngine;

internal sealed class SceneMaskSet : IDisposable
{
    public ID3D11ShaderResourceView? BaseSrv { get; private set; }
    public ID3D11ShaderResourceView? DepthSrv { get; private set; }
    public ID3D11ShaderResourceView? MotionSrv { get; private set; }
    public ID3D11ShaderResourceView? ForegroundSrv { get; private set; }
    public ID3D11ShaderResourceView? WaterSrv { get; private set; }
    public ID3D11ShaderResourceView? LightingSrv { get; private set; }
    public ID3D11ShaderResourceView? OcclusionSrv { get; private set; }

    public int BaseWidth { get; private set; } = 1;
    public int BaseHeight { get; private set; } = 1;

    private readonly List<ID3D11Texture2D> _textures = [];

    public void Load(ID3D11Device device, AppPaths paths, DynamicSceneRecipe recipe)
    {
        Release();

        using var staticDec = new StaticImageDecoder(recipe.SourceImagePath);
        if (!staticDec.TryReadNextFrame(out var baseFrame))
            throw new InvalidOperationException("Failed to decode base wallpaper image.");

        BaseWidth = baseFrame.Width;
        BaseHeight = baseFrame.Height;
        BaseSrv = CreateBgraTexture(device, baseFrame.BgraPixels, baseFrame.Width, baseFrame.Height);

        var (depthR8, dw, dh) = AutoDepthMapGenerator.GetOrCreateDepthMap(
            paths,
            recipe.SourceImagePath,
            recipe.SourceEntryId,
            recipe.Masks.DepthMapPath);
        DepthSrv = CreateR8Texture(device, depthR8, dw, dh);

        MotionSrv = LoadOptionalMask(device, recipe.Masks.MotionMaskPath, fallbackValue: 255);
        ForegroundSrv = LoadOptionalMask(device, recipe.Masks.ForegroundMaskPath, fallbackValue: 0);
        WaterSrv = LoadOptionalMask(device, recipe.Masks.WaterMaskPath, fallbackValue: 0);
        LightingSrv = LoadOptionalMask(device, recipe.Masks.LightingMaskPath, fallbackValue: 0);
        OcclusionSrv = LoadOptionalMask(device, recipe.Masks.OcclusionMaskPath, fallbackValue: 255);
    }

    private ID3D11ShaderResourceView LoadOptionalMask(ID3D11Device device, string? path, byte fallbackValue)
    {
        if (!string.IsNullOrWhiteSpace(path) &&
            File.Exists(path) &&
            WallpaperValidator.ValidateFile(path).IsValid)
        {
            try
            {
                var (gray, w, h) = WicImageHelper.DecodeFirstFrameGray8(path);
                if (gray.Length > 0)
                    return CreateR8Texture(device, gray, w, h);
            }
            catch
            {
            }
        }

        // Graceful 2x2 uniform fallback when no painted mask is supplied locally.
        return CreateR8Texture(device, [fallbackValue, fallbackValue, fallbackValue, fallbackValue], 2, 2);
    }

    private unsafe ID3D11ShaderResourceView CreateBgraTexture(ID3D11Device device, byte[] bgra, int width, int height)
    {
        fixed (byte* p = bgra)
        {
            var desc = new Texture2DDescription
            {
                Width = (uint)Math.Max(1, width),
                Height = (uint)Math.Max(1, height),
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Immutable,
                BindFlags = BindFlags.ShaderResource
            };
            var tex = device.CreateTexture2D(desc, [new SubresourceData((IntPtr)p, (uint)(width * 4))]);
            _textures.Add(tex);
            return device.CreateShaderResourceView(tex);
        }
    }

    private unsafe ID3D11ShaderResourceView CreateR8Texture(ID3D11Device device, byte[] r8, int width, int height)
    {
        fixed (byte* p = r8)
        {
            var desc = new Texture2DDescription
            {
                Width = (uint)Math.Max(1, width),
                Height = (uint)Math.Max(1, height),
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.R8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Immutable,
                BindFlags = BindFlags.ShaderResource
            };
            var tex = device.CreateTexture2D(desc, [new SubresourceData((IntPtr)p, (uint)Math.Max(1, width))]);
            _textures.Add(tex);
            return device.CreateShaderResourceView(tex);
        }
    }

    public void Release()
    {
        BaseSrv?.Dispose(); BaseSrv = null;
        DepthSrv?.Dispose(); DepthSrv = null;
        MotionSrv?.Dispose(); MotionSrv = null;
        ForegroundSrv?.Dispose(); ForegroundSrv = null;
        WaterSrv?.Dispose(); WaterSrv = null;
        LightingSrv?.Dispose(); LightingSrv = null;
        OcclusionSrv?.Dispose(); OcclusionSrv = null;

        foreach (var tex in _textures)
            tex.Dispose();
        _textures.Clear();
    }

    public void Dispose() => Release();
}
