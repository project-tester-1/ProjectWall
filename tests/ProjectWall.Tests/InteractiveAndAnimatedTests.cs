using System.Text;
using System.Text.Json;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Rendering;
using Vortice.D3DCompiler;
using Xunit;

namespace ProjectWall.Tests;

public class InteractiveAndAnimatedTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_int_{Guid.NewGuid():N}");

    public InteractiveAndAnimatedTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Theory]
    [InlineData("GIF87a")]
    [InlineData("GIF89a")]
    public void ValidatesGif87aAndGif89aMagicBytes(string header)
    {
        var gifPath = Path.Combine(_tempDir, $"{header}.gif");
        var bytes = new List<byte>();
        bytes.AddRange(Encoding.ASCII.GetBytes(header));
        // Minimal Logical Screen Descriptor (no GCT) + 1 Image Descriptor (0x2C) + Trailer (0x3B)
        bytes.AddRange([0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00]);
        bytes.Add(0x2C);
        bytes.AddRange([0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
        bytes.AddRange([0x02, 0x00, 0x3B]);
        File.WriteAllBytes(gifPath, bytes.ToArray());

        var result = WallpaperValidator.ValidateFile(gifPath);
        Assert.True(result.IsValid);
        Assert.Equal(WallpaperKind.Static, result.Kind);
    }

    [Fact]
    public void DetectsMultiFrameGifAndAnimatedWebpAsAnimatedImage()
    {
        var animGif = Path.Combine(_tempDir, "anim.gif");
        var gifBytes = new List<byte>();
        gifBytes.AddRange(Encoding.ASCII.GetBytes("GIF89a"));
        gifBytes.AddRange([0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00]);
        // Frame 1
        gifBytes.Add(0x2C);
        gifBytes.AddRange([0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
        gifBytes.AddRange([0x02, 0x01, 0x00, 0x00]);
        // Frame 2
        gifBytes.Add(0x2C);
        gifBytes.AddRange([0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
        gifBytes.AddRange([0x02, 0x00, 0x3B]);
        File.WriteAllBytes(animGif, gifBytes.ToArray());

        var gifResult = WallpaperValidator.ValidateFile(animGif);
        Assert.True(gifResult.IsValid);
        Assert.Equal(WallpaperKind.AnimatedImage, gifResult.Kind);

        var animWebp = Path.Combine(_tempDir, "anim.webp");
        byte[] webpBytes =
        [
            (byte)'R', (byte)'I', (byte)'F', (byte)'F',
            0x20, 0x00, 0x00, 0x00,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P',
            (byte)'V', (byte)'P', (byte)'8', (byte)'X',
            0x0A, 0x00, 0x00, 0x00,
            0x02, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        ];
        File.WriteAllBytes(animWebp, webpBytes);

        var webpResult = WallpaperValidator.ValidateFile(animWebp);
        Assert.True(webpResult.IsValid);
        Assert.Equal(WallpaperKind.AnimatedImage, webpResult.Kind);
    }

    [Fact]
    public void ValidatesApplyInteractivePresetAndUpdateEffectParamsIpc()
    {
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyInteractivePreset, "-1|constellation_pulse"), out _));
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyInteractivePreset, "0|minimal_clock_grid"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyInteractivePreset, "-1|unknown_preset"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyInteractivePreset, "99|liquid_aurora"), out _));

        var validUpdate = JsonSerializer.Serialize(new EffectParamsUpdate(Speed: 1.5, Intensity: 1.2, AccentHex: "#38BDF8", CursorReactive: true, Difficulty: GameDifficulty.Hard));
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.UpdateEffectParams, validUpdate), out _));

        var badDifficulty = JsonSerializer.Serialize(new EffectParamsUpdate(Difficulty: (GameDifficulty)99));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.UpdateEffectParams, badDifficulty), out _));

        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyInteractivePreset, "-1|quantum_vortex"), out _));

        var badSpeed = JsonSerializer.Serialize(new EffectParamsUpdate(Speed: 5.0));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.UpdateEffectParams, badSpeed), out _));

        var badHex = JsonSerializer.Serialize(new EffectParamsUpdate(AccentHex: "not-a-hex"));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.UpdateEffectParams, badHex), out _));
    }

    [Fact]
    public void AppSettingsRoundTripsInteractiveProperties()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app"), Path.Combine(_tempDir, "local"));
        var settings = new AppSettings
        {
            ActiveWallpaperKind = WallpaperKind.Interactive,
            ActiveInteractivePresetId = "cyber_horizon",
            InteractiveSpeed = 1.75,
            InteractiveIntensity = 1.35,
            InteractiveAccentHex = "#FACC15",
            InteractiveCursorReactive = false,
            InteractiveDifficulty = GameDifficulty.Hard
        };

        settings.Save(paths);
        var loaded = AppSettings.Load(paths);

        Assert.Equal(WallpaperKind.Interactive, loaded.ActiveWallpaperKind);
        Assert.Equal("cyber_horizon", loaded.ActiveInteractivePresetId);
        Assert.Equal(1.75, loaded.InteractiveSpeed);
        Assert.Equal(1.35, loaded.InteractiveIntensity);
        Assert.Equal("#FACC15", loaded.InteractiveAccentHex);
        Assert.False(loaded.InteractiveCursorReactive);
        Assert.Equal(GameDifficulty.Hard, loaded.InteractiveDifficulty);

        // Legacy settings.json without InteractiveDifficulty defaults to Normal.
        var legacyFile = Path.Combine(paths.ConfigDir, "settings.json");
        File.WriteAllText(legacyFile, """{"ActiveInteractivePresetId":"retro_arcade"}""");
        var legacyLoaded = AppSettings.Load(paths);
        Assert.Equal(GameDifficulty.Normal, legacyLoaded.InteractiveDifficulty);
    }

    [Fact]
    public void PresetCatalogReflectsRemovalsAndFourteenBuiltInWebPresets()
    {
        Assert.Equal(7, InteractivePresets.All.Count);
        Assert.Null(InteractivePresets.FindById("quantum_vortex"));
        Assert.NotNull(InteractivePresets.FindById("liquid_aurora"));
        Assert.NotNull(InteractivePresets.FindById("constellation_pulse"));

        Assert.Equal(13, BuiltInWebPresets.All.Count);
        Assert.DoesNotContain(BuiltInWebPresets.All, p => p.Id == "preset_orbital_garden");
        Assert.DoesNotContain(BuiltInWebPresets.All, p => p.Id == "preset_origami_mesh");
        Assert.DoesNotContain(BuiltInWebPresets.All, p => p.Id == "preset_synth_pad");
        Assert.Contains(BuiltInWebPresets.All, p => p.Id == "preset_grand_piano");
        Assert.Contains(BuiltInWebPresets.All, p => p.Id == "preset_void_invaders");
    }

    [Fact]
    public void RetroArcadeStateSupportsDifficultyModesAndEnemyShots()
    {
        var easy = new RetroArcadeState();
        var hard = new RetroArcadeState();
        float easyBullets = 0, hardBullets = 0;

        for (var step = 0; step < 180; step++)
        {
            var eOut = easy.Step(0.05f, 0.5f, 10f, 1.0f, true, GameDifficulty.Easy);
            var hOut = hard.Step(0.05f, 0.5f, 10f, 1.0f, true, GameDifficulty.Hard);
            Assert.False(float.IsNaN(eOut.X) || float.IsNaN(hOut.X));
            Assert.InRange(eOut.X, 0.08f, 0.92f);
            Assert.InRange(hOut.X, 0.08f, 0.92f);
            if (easy.EnemyBulletPacked >= 0f) easyBullets++;
            if (hard.EnemyBulletPacked >= 0f) hardBullets++;
        }

        Assert.Equal(0, easyBullets);
        Assert.True(hardBullets > 0, "Hard difficulty should fire enemy laser bolts.");

        // Large dt stability check
        var clamped = hard.Step(0.25f, 0.99f, 0.01f, 1.0f, true, GameDifficulty.Hard);
        Assert.InRange(clamped.X, 0.08f, 0.92f);

        // Verify authoritative AlienSwayX stays bounded within [-0.07, 0.07] so Level + (0.5 + sway) never overflows level integer
        Assert.InRange(hard.AlienSwayX, -0.07f, 0.07f);
    }

    [Fact]
    public void RetroArcadeShaderUsesSynchronizedSwayAndValidBadgeGlyphs()
    {
        var retroHlsl = ShaderEffectPresenter.ShaderSources["retro_arcade"];
        Assert.Contains("frac(ExtraParams.x) - 0.5", retroHlsl, StringComparison.Ordinal);
        Assert.Contains("31207, 24429, 23533", retroHlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("float2(0.018, 0.022)", retroHlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void AllInteractiveShadersCompileAndQuantumVortexIsRemoved()
    {
        var sources = ShaderEffectPresenter.ShaderSources;
        Assert.False(sources.ContainsKey("quantum_vortex"));
        Assert.Equal(InteractivePresets.All.Count, sources.Count);

        var vs = Compiler.Compile(ShaderEffectPresenter.VertexShaderSource, "main", "FullscreenVS.hlsl", "vs_5_0");
        Assert.True(vs.Length > 0);

        foreach (var preset in InteractivePresets.All)
        {
            Assert.True(sources.TryGetValue(preset.ShaderKey, out var hlsl), $"Missing shader {preset.ShaderKey}");
            var ps = Compiler.Compile(hlsl!, "main", $"{preset.ShaderKey}.hlsl", "ps_5_0");
            Assert.True(ps.Length > 0);
        }

        // Constellation Pulse must anchor stars without shifting the whole sky with cursor parallax
        Assert.DoesNotContain("uv - par", sources["constellation_pulse"], StringComparison.Ordinal);
        // Rebuilt Liquid Aurora must use glossy procedural liquid ribbons on OLED black without legacy aurora/tri2 code
        Assert.DoesNotContain("tri2", sources["liquid_aurora"], StringComparison.Ordinal);
        Assert.DoesNotContain("sampleAuroraSky", sources["liquid_aurora"], StringComparison.Ordinal);
        Assert.Contains("evalLiquid", sources["liquid_aurora"], StringComparison.Ordinal);
        // Rebuilt Cyber Horizon must use forward-moving golden cloud ocean and foreground mountain ridges
        Assert.Contains("cloudOceanFbm", sources["cyber_horizon"], StringComparison.Ordinal);
        Assert.Contains("leftPeak", sources["cyber_horizon"], StringComparison.Ordinal);
        // Samurai Clock uses DateParams and vector glyph rendering
        Assert.Contains("DateParams", sources["minimal_clock_grid"], StringComparison.Ordinal);
        Assert.Contains("sampleGlyph", sources["minimal_clock_grid"], StringComparison.Ordinal);
        // Infinity Runner uses DragonJoints zone descriptors and 10 zone variants
        Assert.Contains("DragonJoints", sources["infinity_runner"], StringComparison.Ordinal);
        // White Dragon uses skeletal wing fans
        Assert.Contains("sampleWingFan", sources["white_dragon"], StringComparison.Ordinal);
    }

    [Fact]
    public void InfinityRunnerStateRampsSpeedAndRegeneratesTenZones()
    {
        var easy = new InfinityRunnerState();
        var hard = new InfinityRunnerState();
        Span<System.Numerics.Vector4> zones = stackalloc System.Numerics.Vector4[InfinityRunnerState.VisibleSegments];
        var seenZones = new HashSet<int>();

        float initialSpeed = 0f;
        float finalSpeed = 0f;

        for (var i = 0; i < 420; i++)
        {
            var eOut = easy.Step(0.05f, 0.35f, 1.0f, true, GameDifficulty.Easy, zones);
            var hOut = hard.Step(0.05f, 0.65f, 1.0f, true, GameDifficulty.Hard, zones);
            if (i == 0) initialSpeed = hOut.Z;
            finalSpeed = hOut.Z;

            Assert.False(float.IsNaN(eOut.X) || float.IsNaN(hOut.X));
            Assert.InRange(eOut.X, -1.5f, 1.5f);
            Assert.InRange(hOut.X, -1.5f, 1.5f);
            for (var s = 0; s < InfinityRunnerState.VisibleSegments; s++)
            {
                var zType = (int)MathF.Round(zones[s].X);
                Assert.InRange(zType, 0, InfinityRunnerState.ZoneVariantCount - 1);
                seenZones.Add(zType);
            }
        }

        Assert.True(finalSpeed > initialSpeed, "InfinityRunnerState speed should ramp progressively over distance.");
        Assert.True(hard.CurrentSpeed > easy.CurrentSpeed, "Hard difficulty should run faster than Easy.");
        Assert.Equal(InfinityRunnerState.ZoneVariantCount, seenZones.Count);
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
