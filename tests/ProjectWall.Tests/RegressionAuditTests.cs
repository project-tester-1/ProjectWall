using System.Text.Json;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using Xunit;

namespace ProjectWall.Tests;

public class RegressionAuditTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_reg_{Guid.NewGuid():N}");

    public RegressionAuditTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Theory]
    [InlineData(@"\\127.0.0.1\c$\test.png", ValidationStatus.InvalidPath)]
    [InlineData(@"\\fileserver\share\wall.mp4", ValidationStatus.InvalidPath)]
    public void RejectsUncPaths(string uncPath, ValidationStatus expected)
    {
        var result = WallpaperValidator.ValidateFile(uncPath);
        Assert.False(result.IsValid);
        Assert.Equal(expected, result.Status);
    }

    [Theory]
    [InlineData("script.ps1")]
    [InlineData("shortcut.lnk")]
    [InlineData("vector.svg")]
    [InlineData("page.html")]
    public void RejectsDangerousExtensions(string fileName)
    {
        var path = Path.Combine(_tempDir, fileName);
        File.WriteAllText(path, "dummy");

        var result = WallpaperValidator.ValidateFile(path);
        Assert.False(result.IsValid);
        Assert.Equal(ValidationStatus.BlockedExtension, result.Status);
    }

    [Fact]
    public void ReadsPngAndBmpDimensionsAccurately()
    {
        var pngPath = Path.Combine(_tempDir, "dim.png");
        byte[] png =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x07, 0x80, // 1920
            0x00, 0x00, 0x04, 0x38, // 1080
            0x08, 0x06, 0x00, 0x00, 0x00
        ];
        File.WriteAllBytes(pngPath, png);

        var (pw, ph) = WallpaperImporter.TryReadImageDimensions(pngPath);
        Assert.Equal(1920, pw);
        Assert.Equal(1080, ph);

        var bmpPath = Path.Combine(_tempDir, "dim.bmp");
        byte[] bmp = new byte[30];
        bmp[0] = 0x42;
        bmp[1] = 0x4D;
        BitConverter.GetBytes(2560).CopyTo(bmp, 18);
        BitConverter.GetBytes(1440).CopyTo(bmp, 22);
        File.WriteAllBytes(bmpPath, bmp);

        var (bw, bh) = WallpaperImporter.TryReadImageDimensions(bmpPath);
        Assert.Equal(2560, bw);
        Assert.Equal(1440, bh);
    }

    [Fact]
    public void SettingsPersistFitModeAndClosePreference()
    {
        var baseDir = Path.Combine(_tempDir, "app");
        var localAppData = Path.Combine(_tempDir, "local");
        var paths = new AppPaths(baseDir, localAppData);

        var now = DateTimeOffset.UtcNow;
        var settings = new AppSettings
        {
            FitMode = WallpaperFitMode.Fit,
            HasAskedClosePreference = true,
            CloseToTrayOnExit = false,
            ActiveWallpaperPath = "wall_01.mp4",
            ActiveMonitorIndex = 1,
            LastModifiedUtc = now,
            PerMonitorStaticWallpapers = new Dictionary<int, string> { [0] = "a.png", [1] = "b.png" }
        };
        settings.Save(paths);

        var loaded = AppSettings.Load(paths);
        Assert.Equal(WallpaperFitMode.Fit, loaded.FitMode);
        Assert.True(loaded.HasAskedClosePreference);
        Assert.False(loaded.CloseToTrayOnExit);
        Assert.Equal("wall_01.mp4", loaded.ActiveWallpaperPath);
        Assert.Equal(1, loaded.ActiveMonitorIndex);
        Assert.Equal(now, loaded.LastModifiedUtc);
        Assert.Equal("b.png", loaded.PerMonitorStaticWallpapers[1]);
    }

    [Fact]
    public void RendererDiagnosticsSerializesCleanly()
    {
        var diag = new RendererDiagnostics("Running", 28.4, "sample.mp4", "None", 30, false);
        var json = JsonSerializer.Serialize(diag);
        var parsed = JsonSerializer.Deserialize<RendererDiagnostics>(json);

        Assert.NotNull(parsed);
        Assert.Equal("Running", parsed!.State);
        Assert.Equal(28.4, parsed.WorkingSetMb);
        Assert.Equal("sample.mp4", parsed.ActiveWallpaper);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
