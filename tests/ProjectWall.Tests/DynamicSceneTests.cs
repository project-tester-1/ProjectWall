using System.Text.Json;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Media;
using ProjectWall.Renderer.Rendering.EffectsEngine;
using Vortice.D3DCompiler;
using Xunit;

namespace ProjectWall.Tests;

public class DynamicSceneTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_dyn_{Guid.NewGuid():N}");

    public DynamicSceneTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void DynamicSceneStorePersistsAndRemovesRecipes()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app1"), Path.Combine(_tempDir, "local1"));
        using var store = new DynamicSceneStore(paths);

        var imgPath = Path.Combine(paths.LibraryDir, "sample.png");
        File.WriteAllBytes(imgPath, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var recipe = DynamicScenePresets.All[2].ToRecipe(
            "scene01",
            "Rainy City",
            imgPath,
            "sampleid",
            new SceneMaskPaths(DepthMapPath: null, WaterMaskPath: imgPath),
            RenderQualityProfile.High);
        store.AddOrUpdate(recipe);

        using var reloaded = new DynamicSceneStore(paths);
        var fetched = reloaded.FindById("scene01");
        Assert.NotNull(fetched);
        Assert.Equal("Rainy City", fetched!.Name);
        Assert.Equal("Rainy Window", fetched.PresetStyle);
        Assert.True(fetched.Surface.Enabled);
        Assert.Equal(0.75f, fetched.Surface.RainAmount);
        Assert.Equal(0.40f, fetched.Atmosphere.MistStrength);
        Assert.Equal(RenderQualityProfile.High, fetched.QualityProfile);
        Assert.Equal(imgPath, fetched.Masks.WaterMaskPath);

        reloaded.Remove("scene01");
        Assert.Empty(reloaded.Recipes);
        Assert.True(File.Exists(imgPath));
    }

    [Fact]
    public void DynamicSceneStoreMigratesLegacyFlatJsonWithoutNullSubConfigs()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app_leg"), Path.Combine(_tempDir, "local_leg"));
        paths.EnsureDirectoriesExist();
        var cfgPath = Path.Combine(paths.ConfigDir, "dynamic_scenes.json");
        File.WriteAllText(cfgPath, """
            [
              {
                "Id": "legacy01",
                "Name": "1 (Dynamic)",
                "SourceImagePath": "sample.jpg",
                "PresetStyle": "Still Depth",
                "ParallaxStrength": 0.65,
                "CreatedAtUtc": "2026-12-10T00:00:00Z"
              }
            ]
            """);

        using var store = new DynamicSceneStore(paths);
        var fetched = store.FindById("legacy01");
        Assert.NotNull(fetched);
        Assert.Equal("Minimal Depth", fetched!.PresetStyle);
        Assert.NotNull(fetched.Camera);
        Assert.NotNull(fetched.Motion);
        Assert.NotNull(fetched.Atmosphere);
        Assert.NotNull(fetched.Lighting);
        Assert.NotNull(fetched.Surface);
        Assert.NotNull(fetched.Nature);
        Assert.NotNull(fetched.Finishing);
        Assert.NotNull(fetched.Masks);

        var turboRecipe = DynamicScenePresets.All[0].ToRecipe("turbo01", "Turbo Portrait", "sample.jpg", qualityProfile: RenderQualityProfile.Turbo);
        store.AddOrUpdate(turboRecipe);
        using var reloadedTurbo = new DynamicSceneStore(paths);
        var fetchedTurbo = reloadedTurbo.FindById("turbo01");
        Assert.NotNull(fetchedTurbo);
        Assert.Equal(RenderQualityProfile.Turbo, fetchedTurbo!.QualityProfile);
    }

    [Fact]
    public void DynamicScenePresetsHaveUniqueNamesAndExpectedSet()
    {
        var expected = new[]
        {
            "Living Portrait",
            "Cinematic Landscape",
            "Rainy Window",
            "Cyberpunk",
            "Nature Alive",
            "Minimal Depth"
        };

        Assert.Equal(expected.Length, DynamicScenePresets.All.Count);
        Assert.Equal(expected, DynamicScenePresets.All.Select(p => p.Name).ToArray());

        foreach (var preset in DynamicScenePresets.All)
        {
            Assert.NotNull(DynamicScenePresets.FindByName(preset.Name));
            Assert.True(preset.Camera.Enabled);
            Assert.InRange(preset.Camera.Overscan, 0.0f, 0.2f);
        }
    }

    [Fact]
    public void Engine2ShadersCompileCleanly()
    {
        var vs = Compiler.Compile(EffectShaders.FullscreenVertexShader, "main", "EffectShaders.vs", "vs_5_0");
        Assert.True(vs.Length > 0);

        string[] pixelShaders =
        [
            EffectShaders.CameraParallaxPs,
            EffectShaders.OrganicMotionPs,
            EffectShaders.NatureAlivePs,
            EffectShaders.AtmospherePs,
            EffectShaders.SurfaceGlassPs,
            EffectShaders.LightingEnergyPs,
            EffectShaders.CompositePs
        ];

        foreach (var psSource in pixelShaders)
        {
            var bytecode = Compiler.Compile(psSource, "main", "EffectShaders.ps", "ps_5_0");
            Assert.True(bytecode.Length > 0);
        }
    }

    [Fact]
    public void ValidatesDynamicSceneIpcCommands()
    {
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyDynamicScene, "-1|scene01"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyDynamicScene, "99|scene01"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyDynamicScene, "0|"), out _));

        var validImg = Path.Combine(_tempDir, "bg.png");
        File.WriteAllBytes(validImg, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var validRecipe = DynamicScenePresets.All[0].ToRecipe("s1", "Test", validImg);
        var validJson = JsonSerializer.Serialize(validRecipe);
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.PreviewDynamicSceneParams, validJson), out _));

        var videoRecipe = DynamicScenePresets.All[0].ToRecipe("s2", "Bad", Path.Combine(_tempDir, "clip.mp4"));
        File.WriteAllBytes(videoRecipe.SourceImagePath, [0x00, 0x00, 0x00, 0x18]);
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.PreviewDynamicSceneParams, JsonSerializer.Serialize(videoRecipe)), out _));
    }

    [Fact]
    public void AutoDepthMapGeneratorRespectsMaxWidthAndOutputLength()
    {
        const int srcW = 1024;
        const int srcH = 512;
        var bgra = new byte[srcW * srcH * 4];
        for (var y = 0; y < srcH; y++)
        {
            for (var x = 0; x < srcW; x++)
            {
                var i = (y * srcW + x) * 4;
                var edge = (x > 400 && x < 620 && y > 150 && y < 380) ? (byte)240 : (byte)30;
                bgra[i] = edge;
                bgra[i + 1] = edge;
                bgra[i + 2] = edge;
                bgra[i + 3] = 255;
            }
        }

        var (depth, width, height) = AutoDepthMapGenerator.GenerateFromBgra(bgra, srcW, srcH);

        Assert.InRange(width, 1, AutoDepthMapGenerator.MaxDepthWidth);
        Assert.Equal(512, width);
        Assert.Equal(256, height);
        Assert.Equal(width * height, depth.Length);
        Assert.True(depth[240 * width + 10] > depth[10 * width + 10]);
    }

    [Fact]
    public void WicImageHelperSavesAndDecodesGray8PngAndStaticImageDecoderReadsIt()
    {
        var pngPath = Path.Combine(_tempDir, "wic_roundtrip.png");
        byte[] gray = [10, 80, 160, 240];
        WicImageHelper.SaveGray8Png(pngPath, gray, 2, 2);

        Assert.True(File.Exists(pngPath));
        var (decodedGray, gw, gh) = WicImageHelper.DecodeFirstFrameGray8(pngPath);
        Assert.Equal(2, gw);
        Assert.Equal(2, gh);
        Assert.Equal(gray, decodedGray);

        using var staticDec = new StaticImageDecoder(pngPath);
        Assert.Equal(2, staticDec.Width);
        Assert.Equal(2, staticDec.Height);
        Assert.True(staticDec.TryReadNextFrame(out var frame));
        Assert.Equal(16, frame.BgraPixels.Length);
        Assert.Equal(10, frame.BgraPixels[0]);
        Assert.Equal(240, frame.BgraPixels[12]);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
        }
    }
}
