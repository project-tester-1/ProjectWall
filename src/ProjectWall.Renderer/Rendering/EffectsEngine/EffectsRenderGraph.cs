using System.Numerics;
using System.Runtime.InteropServices;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace ProjectWall.Renderer.Rendering.EffectsEngine;

internal sealed class EffectsRenderGraph : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 16)]
    private struct PassConstants
    {
        public Vector2 Resolution;
        public float Time;
        public float DeltaTime;
        public Vector4 Mouse;
        public float ClickAge;
        public float QualityLevel;
        public float FitMode;
        public float ImageAspect;
        public Vector4 P0;
        public Vector4 P1;
    }

    private readonly D3D11Presenter _presenter;
    private readonly RenderTargetPool _rtPool;
    private readonly SceneMaskSet _masks = new();
    private readonly ID3D11VertexShader _fullscreenVs;
    private readonly ID3D11PixelShader _cameraPs;
    private readonly ID3D11PixelShader _motionPs;
    private readonly ID3D11PixelShader _naturePs;
    private readonly ID3D11PixelShader _atmospherePs;
    private readonly ID3D11PixelShader _surfacePs;
    private readonly ID3D11PixelShader _lightingPs;
    private readonly ID3D11PixelShader _compositePs;
    private readonly ID3D11Buffer _constantBuffer;
    private readonly ID3D11SamplerState _linearClampSampler;
    private string? _loadedSignature;

    public EffectsRenderGraph(D3D11Presenter presenter)
    {
        _presenter = presenter;
        _rtPool = new RenderTargetPool(presenter.Device);

        var vsBlob = Compiler.Compile(EffectShaders.FullscreenVertexShader, "main", "EffectVS.hlsl", "vs_5_0");
        _fullscreenVs = presenter.Device.CreateVertexShader(vsBlob.Span);

        _cameraPs = CompilePixel(EffectShaders.CameraParallaxPs, "CameraParallaxPass.hlsl");
        _motionPs = CompilePixel(EffectShaders.OrganicMotionPs, "OrganicMotionPass.hlsl");
        _naturePs = CompilePixel(EffectShaders.NatureAlivePs, "NatureAlivePass.hlsl");
        _atmospherePs = CompilePixel(EffectShaders.AtmospherePs, "AtmospherePass.hlsl");
        _surfacePs = CompilePixel(EffectShaders.SurfaceGlassPs, "SurfaceGlassPass.hlsl");
        _lightingPs = CompilePixel(EffectShaders.LightingEnergyPs, "LightingEnergyPass.hlsl");
        _compositePs = CompilePixel(EffectShaders.CompositePs, "CompositePass.hlsl");

        var cbDesc = new BufferDescription
        {
            ByteWidth = (uint)Marshal.SizeOf<PassConstants>(),
            Usage = ResourceUsage.Dynamic,
            BindFlags = BindFlags.ConstantBuffer,
            CPUAccessFlags = CpuAccessFlags.Write
        };
        _constantBuffer = presenter.Device.CreateBuffer(cbDesc);

        _linearClampSampler = presenter.Device.CreateSamplerState(new SamplerDescription
        {
            Filter = Filter.MinMagMipLinear,
            AddressU = TextureAddressMode.Clamp,
            AddressV = TextureAddressMode.Clamp,
            AddressW = TextureAddressMode.Clamp
        });
    }

    public void EnsureSceneLoaded(AppPaths paths, DynamicSceneRecipe recipe)
    {
        var sig = string.Join("|",
            recipe.SourceImagePath,
            recipe.Masks.DepthMapPath,
            recipe.Masks.MotionMaskPath,
            recipe.Masks.ForegroundMaskPath,
            recipe.Masks.WaterMaskPath,
            recipe.Masks.LightingMaskPath,
            recipe.Masks.OcclusionMaskPath);

        if (string.Equals(_loadedSignature, sig, StringComparison.OrdinalIgnoreCase) && _masks.BaseSrv is not null)
            return;

        _masks.Load(_presenter.Device, paths, recipe);
        _loadedSignature = sig;
    }

    public void TrimRenderTargets() => _rtPool.ReleaseTargets();

    public void ReleaseSceneResources()
    {
        _loadedSignature = null;
        _masks.Release();
        _rtPool.ReleaseTargets();
    }

    public void RenderFrame(
        DynamicSceneRecipe recipe,
        WallpaperFitMode fitMode,
        float timeSeconds,
        float deltaSeconds,
        float cursorX,
        float cursorY,
        float clickX,
        float clickY,
        float clickAge,
        bool syncVBlank)
    {
        if (_masks.BaseSrv is null || _masks.DepthSrv is null)
            return;

        var renderScale = recipe.QualityProfile switch
        {
            RenderQualityProfile.Turbo => 0.55f,
            RenderQualityProfile.Low => 0.65f,
            RenderQualityProfile.Balanced => 0.85f,
            _ => 1.0f
        };
        var scaledW = Math.Max(1, (int)MathF.Round(_presenter.TargetWidth * renderScale));
        var scaledH = Math.Max(1, (int)MathF.Round(_presenter.TargetHeight * renderScale));
        _rtPool.EnsureSize(scaledW, scaledH);
        var ping = _rtPool.Ping!;
        var pong = _rtPool.Pong!;

        var ctx = _presenter.Context;
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.IASetInputLayout(null);
        ctx.OMSetBlendState(null);
        ctx.VSSetShader(_fullscreenVs);
        ctx.PSSetConstantBuffer(0, _constantBuffer);
        ctx.PSSetSampler(0, _linearClampSampler);

        // Pass 1: Scene Preparation + 2.5D Camera Parallax (BaseSrv -> ping)
        RunPass(
            _cameraPs,
            _masks.BaseSrv,
            ping.Rtv,
            ping.Width,
            ping.Height,
            fitMode,
            timeSeconds,
            deltaSeconds,
            cursorX,
            cursorY,
            clickX,
            clickY,
            clickAge,
            recipe.QualityProfile,
            new Vector4(
                recipe.Camera.Enabled ? 1f : 0f,
                Math.Clamp(recipe.Camera.ParallaxStrength, 0f, 2f),
                Math.Clamp(recipe.Camera.MotionSpeed, 0.2f, 2.5f),
                recipe.Camera.CursorReactive ? 1f : 0f),
            new Vector4(recipe.Camera.Overscan, 0f, 0f, 0f));

        var current = ping;
        var next = pong;

        // Pass 2: Living Artwork (Organic Motion)
        if (recipe.Motion.Enabled)
        {
            RunPass(
                _motionPs,
                current.Srv,
                next.Rtv,
                next.Width,
                next.Height,
                fitMode,
                timeSeconds,
                deltaSeconds,
                cursorX,
                cursorY,
                clickX,
                clickY,
                clickAge,
                recipe.QualityProfile,
                new Vector4(
                    Math.Clamp(recipe.Motion.BreathingStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Motion.WindStrength, -1f, 1f),
                    Math.Clamp(recipe.Motion.DeformationScale, 0f, 1.5f),
                    Math.Clamp(recipe.Camera.MotionSpeed, 0.2f, 2.5f)),
                Vector4.Zero);
            (current, next) = (next, current);
        }

        // Pass 3: Nature Alive (Foliage Sway + Water Caustics / Ripples)
        if (recipe.Nature.Enabled)
        {
            RunPass(
                _naturePs,
                current.Srv,
                next.Rtv,
                next.Width,
                next.Height,
                fitMode,
                timeSeconds,
                deltaSeconds,
                cursorX,
                cursorY,
                clickX,
                clickY,
                clickAge,
                recipe.QualityProfile,
                new Vector4(
                    (float)recipe.Nature.WaterMode,
                    Math.Clamp(recipe.Nature.CausticsStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Nature.FoliageSway, 0f, 1.5f),
                    Math.Clamp(recipe.Camera.MotionSpeed, 0.2f, 2.5f)),
                new Vector4(recipe.Motion.WindStrength, recipe.Camera.CursorReactive ? 1f : 0f, 0f, 0f));
            (current, next) = (next, current);
        }

        // Pass 4: Cinematic Atmosphere (Mist, Haze, Light Shafts, Scattering)
        if (recipe.Atmosphere.Enabled)
        {
            RunPass(
                _atmospherePs,
                current.Srv,
                next.Rtv,
                next.Width,
                next.Height,
                fitMode,
                timeSeconds,
                deltaSeconds,
                cursorX,
                cursorY,
                clickX,
                clickY,
                clickAge,
                recipe.QualityProfile,
                new Vector4(
                    Math.Clamp(recipe.Atmosphere.MistStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Atmosphere.HazeStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Atmosphere.LightRaysStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Atmosphere.ScatteringStrength, 0f, 1.5f)),
                new Vector4(
                    Math.Clamp(recipe.Camera.MotionSpeed, 0.2f, 2.5f),
                    recipe.Motion.WindStrength,
                    recipe.Camera.CursorReactive ? 1f : 0f,
                    0f));
            (current, next) = (next, current);
        }

        // Pass 5: Living Glass (Droplets, Refraction, Trails, Reflections)
        if (recipe.Surface.Enabled)
        {
            RunPass(
                _surfacePs,
                current.Srv,
                next.Rtv,
                next.Width,
                next.Height,
                fitMode,
                timeSeconds,
                deltaSeconds,
                cursorX,
                cursorY,
                clickX,
                clickY,
                clickAge,
                recipe.QualityProfile,
                new Vector4(
                    Math.Clamp(recipe.Surface.RainAmount, 0f, 1f),
                    Math.Clamp(recipe.Surface.TrailStrength, 0f, 1f),
                    Math.Clamp(recipe.Surface.ReflectionStrength, 0f, 1f),
                    Math.Clamp(recipe.Camera.MotionSpeed, 0.2f, 2.5f)),
                new Vector4(recipe.Motion.WindStrength, 0f, 0f, 0f));
            (current, next) = (next, current);
        }

        // Pass 6: Neon Energy (Selective Bloom, Cursor Rim Light, Chromatic Edge)
        if (recipe.Lighting.Enabled)
        {
            RunPass(
                _lightingPs,
                current.Srv,
                next.Rtv,
                next.Width,
                next.Height,
                fitMode,
                timeSeconds,
                deltaSeconds,
                cursorX,
                cursorY,
                clickX,
                clickY,
                clickAge,
                recipe.QualityProfile,
                new Vector4(
                    Math.Clamp(recipe.Lighting.BloomStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Lighting.BloomThreshold, 0.3f, 0.95f),
                    Math.Clamp(recipe.Lighting.CursorLightStrength, 0f, 1.5f),
                    Math.Clamp(recipe.Lighting.ChromaticStrength, 0f, 1.5f)),
                new Vector4(
                    recipe.Camera.CursorReactive ? 1f : 0f,
                    Math.Clamp(recipe.Camera.MotionSpeed, 0.2f, 2.5f),
                    0f,
                    0f));
            (current, next) = (next, current);
        }

        // Pass 7: Final Composition & Color Grading (Linear -> sRGB SwapChain)
        RunPass(
            _compositePs,
            current.Srv,
            _presenter.RenderTargetView,
            _presenter.TargetWidth,
            _presenter.TargetHeight,
            fitMode,
            timeSeconds,
            deltaSeconds,
            cursorX,
            cursorY,
            clickX,
            clickY,
            clickAge,
            recipe.QualityProfile,
            new Vector4(
                Math.Clamp(recipe.Finishing.Exposure, 0.5f, 1.8f),
                Math.Clamp(recipe.Finishing.Contrast, 0.7f, 1.4f),
                Math.Clamp(recipe.Finishing.Saturation, 0.5f, 1.5f),
                Math.Clamp(recipe.Finishing.FilmGrain, 0f, 0.06f)),
            new Vector4(Math.Clamp(recipe.Finishing.Vignette, 0f, 0.5f), 0f, 0f, 0f));

        // Unbind SRVs before next frame's RTV writes
        ctx.PSSetShaderResources(0, [null!, null!, null!, null!, null!, null!, null!]);
        _presenter.SwapChain.Present(syncVBlank ? 1u : 0u, PresentFlags.None);
    }

    private void RunPass(
        ID3D11PixelShader ps,
        ID3D11ShaderResourceView srcSrv,
        ID3D11RenderTargetView dstRtv,
        int width,
        int height,
        WallpaperFitMode fitMode,
        float timeSeconds,
        float deltaSeconds,
        float cursorX,
        float cursorY,
        float clickX,
        float clickY,
        float clickAge,
        RenderQualityProfile quality,
        Vector4 p0,
        Vector4 p1)
    {
        var constants = new PassConstants
        {
            Resolution = new Vector2(width, height),
            Time = timeSeconds,
            DeltaTime = deltaSeconds,
            Mouse = new Vector4(cursorX, cursorY, clickX, clickY),
            ClickAge = clickAge,
            QualityLevel = quality == RenderQualityProfile.Turbo ? 0f : (float)quality,
            FitMode = (float)fitMode,
            ImageAspect = (float)_masks.BaseWidth / Math.Max(1, _masks.BaseHeight),
            P0 = p0,
            P1 = p1
        };

        var ctx = _presenter.Context;
        var mapped = ctx.Map(_constantBuffer, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
        try
        {
            Marshal.StructureToPtr(constants, mapped.DataPointer, false);
        }
        finally
        {
            ctx.Unmap(_constantBuffer, 0);
        }

        ctx.OMSetRenderTargets(dstRtv);
        ctx.RSSetViewport(new Viewport(0, 0, width, height, 0f, 1f));
        ctx.PSSetShader(ps);
        ctx.PSSetShaderResources(0, [
            srcSrv,
            _masks.DepthSrv!,
            _masks.MotionSrv!,
            _masks.ForegroundSrv!,
            _masks.WaterSrv!,
            _masks.LightingSrv!,
            _masks.OcclusionSrv!
        ]);
        ctx.Draw(3, 0);
    }

    private ID3D11PixelShader CompilePixel(string source, string name)
    {
        var blob = Compiler.Compile(source, "main", name, "ps_5_0");
        return _presenter.Device.CreatePixelShader(blob.Span);
    }

    public void Dispose()
    {
        _masks.Dispose();
        _rtPool.Dispose();
        _linearClampSampler.Dispose();
        _constantBuffer.Dispose();
        _compositePs.Dispose();
        _lightingPs.Dispose();
        _surfacePs.Dispose();
        _atmospherePs.Dispose();
        _naturePs.Dispose();
        _motionPs.Dispose();
        _cameraPs.Dispose();
        _fullscreenVs.Dispose();
    }
}
