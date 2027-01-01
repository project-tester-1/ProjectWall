using ProjectWall.Core.Ipc;
using ProjectWall.Core.Media;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Rendering;
using Xunit;

namespace ProjectWall.Tests;

public class WebWallpaperTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_web_{Guid.NewGuid():N}");

    public WebWallpaperTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void WebWallpaperImporterAcceptsValidBundleAndRejectsExecutables()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app"), Path.Combine(_tempDir, "local"));
        using var store = new WebWallpaperStore(paths);

        var bundleDir = Path.Combine(_tempDir, "sample_web");
        Directory.CreateDirectory(bundleDir);
        File.WriteAllText(Path.Combine(bundleDir, "index.html"), "<html><body>Hello</body></html>");
        File.WriteAllText(Path.Combine(bundleDir, "project.json"), "{\"title\":\"Sample Web\",\"file\":\"index.html\",\"type\":\"web\",\"preview\":\"preview.png\"}");
        File.WriteAllBytes(Path.Combine(bundleDir, "preview.png"), [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        Assert.True(WebWallpaperImporter.IsWebWallpaperFolder(bundleDir));

        var okResult = WebWallpaperImporter.ImportFolder(paths, store, bundleDir, allowUnscanned: true);
        Assert.True(okResult.Success);
        Assert.NotNull(okResult.Entry);
        Assert.Equal("Sample Web", okResult.Entry!.Name);
        Assert.True(File.Exists(Path.Combine(okResult.Entry.RootDir, "index.html")));
        Assert.NotNull(okResult.Entry.PreviewImagePath);
        Assert.True(File.Exists(okResult.Entry.PreviewImagePath));

        var badDir = Path.Combine(_tempDir, "bad_web");
        Directory.CreateDirectory(badDir);
        File.WriteAllText(Path.Combine(badDir, "index.html"), "<html></html>");
        File.WriteAllBytes(Path.Combine(badDir, "payload.exe"), [0x4D, 0x5A]);

        var badResult = WebWallpaperImporter.ImportFolder(paths, store, badDir, allowUnscanned: true);
        Assert.False(badResult.Success);
        Assert.Contains(".exe", badResult.Message, StringComparison.OrdinalIgnoreCase);

        store.Remove(okResult.Entry.Id);
        Assert.Empty(store.Entries);
        Assert.False(Directory.Exists(okResult.Entry.RootDir));
    }

    [Fact]
    public void ValidatesApplyWebWallpaperIpcCommand()
    {
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyWebWallpaper, "-1|abc123"), out _));
        Assert.True(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyWebWallpaper, "0|abc123"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyWebWallpaper, "99|abc123"), out _));
        Assert.False(IpcProtocol.TryValidateRequest(new IpcRequest(IpcCommandType.ApplyWebWallpaper, "0|"), out _));
    }

    [Fact]
    public void BuiltInWebPresetsAndNewInteractiveShadersResolve()
    {
        Assert.Equal(28, BuiltInWebPresets.All.Count);
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_fire_dragon"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_rubik_cube"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_cozy_cats"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_pixel_mosaic"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_fetch_pup"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_star_atlas"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_hamster_wheel"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_obsidian_kinetic"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_project_wall"));
        foreach (var preset in BuiltInWebPresets.All)
        {
            var entry = BuiltInWebPresets.ResolveEntry(preset.Id);
            Assert.NotNull(entry);
            Assert.True(File.Exists(Path.Combine(entry!.RootDir, entry.EntryFile)));
            Assert.True(File.Exists(Path.Combine(entry.RootDir, "project.json")));
            Assert.True(File.Exists(Path.Combine(entry.RootDir, "preview.png")));
        }

        Assert.Null(BuiltInWebPresets.ResolveEntry("preset_orbital_garden"));
        Assert.Null(BuiltInWebPresets.ResolveEntry("preset_origami_mesh"));
        Assert.Null(BuiltInWebPresets.ResolveEntry("preset_synth_pad"));
        Assert.NotNull(BuiltInWebPresets.ResolveEntry("preset_grand_piano"));

        Assert.Equal(5, InteractivePresets.All.Count);
        Assert.NotNull(InteractivePresets.FindById("white_dragon"));
        Assert.Null(InteractivePresets.FindById("quantum_vortex"));
        Assert.Null(InteractivePresets.FindById("retro_arcade"));
        Assert.Null(InteractivePresets.FindById("infinity_runner"));

        var dragon = new WhiteDragonState();
        Span<System.Numerics.Vector4> joints = stackalloc System.Numerics.Vector4[8];
        dragon.Step(0.016f, 16f / 9f, 0.7f, 0.4f, 1.0f, true, joints);
        Assert.False(float.IsNaN(joints[0].X));
    }

    [Fact]
    public void FluidInkPresetIsCursorOnlyAndIncludesRocketFirecrackerAudio()
    {
        var entry = BuiltInWebPresets.ResolveEntry("preset_fluid_ink");
        Assert.NotNull(entry);
        var js = File.ReadAllText(Path.Combine(entry!.RootDir, "js", "main.js"));

        Assert.DoesNotContain("performance.now() - lastMoveAt > 2000", js, StringComparison.Ordinal);
        Assert.Contains("playRocketFirecracker", js, StringComparison.Ordinal);
        Assert.Contains("playSparkleTick", js, StringComparison.Ordinal);
        Assert.Contains("AudioContext", js, StringComparison.Ordinal);
    }

    [Fact]
    public void BuiltInWebPresetsAndPackAreOfflineAndCopyrightFree()
    {
        string[] forbiddenTerms =
        [
            "http://", "https://", "fetch(", "XMLHttpRequest", "WebSocket(",
            "Capcom", "Resident Evil", "Corki", "Vel'Koz", "weavesilk", "Mega Man", "Dr. Wily"
        ];

        var builtInRoot = Path.Combine(AppContext.BaseDirectory, "WebPresets");
        Assert.True(Directory.Exists(builtInRoot));

        foreach (var preset in BuiltInWebPresets.All)
        {
            var dir = Path.Combine(builtInRoot, preset.FolderKey);
            Assert.True(Directory.Exists(dir), $"Missing built-in preset folder: {preset.FolderKey}");
            foreach (var file in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file);
                if (!ext.Equals(".html", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".json", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".js", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".css", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var content = File.ReadAllText(file)
                    .Replace("http://www.w3.org/2000/svg", string.Empty, StringComparison.OrdinalIgnoreCase);
                foreach (var term in forbiddenTerms)
                {
                    Assert.DoesNotContain(term, content, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        const string packRoot = @"G:\1\ProjectWall_Wallpaper_Pack";
        if (Directory.Exists(packRoot))
        {
            var paths = new AppPaths(Path.Combine(_tempDir, "pack_app"), Path.Combine(_tempDir, "pack_local"));
            using var store = new WebWallpaperStore(paths);

            foreach (var preset in BuiltInWebPresets.All)
            {
                var packDir = Path.Combine(packRoot, preset.FolderKey);
                if (!Directory.Exists(packDir))
                    continue;
                Assert.True(WebWallpaperImporter.IsWebWallpaperFolder(packDir));

                var imported = WebWallpaperImporter.ImportFolder(paths, store, packDir, allowUnscanned: true);
                Assert.True(imported.Success, $"Import failed for {preset.FolderKey}: {imported.Message}");
                Assert.NotNull(imported.Entry);
                Assert.NotNull(imported.Entry!.PreviewImagePath);
                Assert.True(File.Exists(imported.Entry.PreviewImagePath));
            }

            Assert.True(store.Entries.Count >= 20);
        }
    }

    [Fact]
    public void Html5BundlesGuardAudioResumeResizeAndUndoMemory()
    {
        static string ReadBundleCode(string dir) => string.Join(
            "\n",
            Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                .Select(File.ReadAllText));

        var builtInRoot = Path.Combine(AppContext.BaseDirectory, "WebPresets");
        foreach (var preset in BuiltInWebPresets.All)
        {
            var code = ReadBundleCode(Path.Combine(builtInRoot, preset.FolderKey));
            var idx = 0;
            while ((idx = code.IndexOf(".resume()", idx, StringComparison.Ordinal)) >= 0)
            {
                var tail = code.Substring(idx, Math.Min(32, code.Length - idx));
                Assert.Contains(".resume().catch(", tail, StringComparison.Ordinal);
                idx += 9;
            }
        }

        Assert.Contains("prevOrigin", ReadBundleCode(Path.Combine(builtInRoot, "cyber_deck")), StringComparison.Ordinal);
        Assert.Contains("preserveBunkers", ReadBundleCode(Path.Combine(builtInRoot, "void_invaders")), StringComparison.Ordinal);
        Assert.Contains("MAX_UNDO_BYTES", ReadBundleCode(Path.Combine(builtInRoot, "silk_studio")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DesktopHostWindowAndWebWallpaperHostGuardBoundsAndInputTarget()
    {
        var bounds = new System.Drawing.Rectangle(1920, 0, 1920, 1080);
        using var host = new ProjectWall.Renderer.Win32.DesktopHostWindow(bounds);
        Assert.Equal(bounds, host.ScreenBounds);

        var paths = new AppPaths(Path.Combine(_tempDir, "host_app"), Path.Combine(_tempDir, "host_local"));
        using var webHost = new WebWallpaperHost(host, paths);
        Assert.Equal(nint.Zero, webHost.GetInputTargetHwnd());
        await webHost.SetPerformanceConfigAsync(30, false);

        var blueDragonJs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WebPresets", "blue_dragon", "js", "main.js"));
        Assert.DoesNotContain("shadowBlur", blueDragonJs, StringComparison.Ordinal);
        var blueDragonCss = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WebPresets", "blue_dragon", "css", "style.css"));
        Assert.DoesNotContain("backdrop-filter", blueDragonCss, StringComparison.Ordinal);

        var centipedeJs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WebPresets", "reptile_cursor", "js", "main.js"));
        Assert.DoesNotContain("shadowBlur", centipedeJs, StringComparison.Ordinal);
        Assert.Contains("__pwInteractive", centipedeJs, StringComparison.Ordinal);
        Assert.Contains("ghost:", centipedeJs, StringComparison.Ordinal);
        Assert.Contains("ocular:", centipedeJs, StringComparison.Ordinal);
        Assert.Contains("tiger:", centipedeJs, StringComparison.Ordinal);
        Assert.Contains("jewel:", centipedeJs, StringComparison.Ordinal);
        var centipedeCss = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WebPresets", "reptile_cursor", "css", "style.css"));
        Assert.DoesNotContain("backdrop-filter", centipedeCss, StringComparison.Ordinal);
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
