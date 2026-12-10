using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using Xunit;

namespace ProjectWall.Tests;

public class ImporterAndSettingsTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_imp_{Guid.NewGuid():N}");

    public ImporterAndSettingsTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void QuarantinesFileWhenScannerDetectsThreat()
    {
        var baseDir = Path.Combine(_tempDir, "app");
        var localAppData = Path.Combine(_tempDir, "local");
        var paths = new AppPaths(baseDir, localAppData);
        var store = new LibraryStore(paths);

        var srcFile = Path.Combine(_tempDir, "sample.png");
        File.WriteAllBytes(srcFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02]);

        var result = WallpaperImporter.ImportFile(
            srcFile,
            paths,
            store,
            _ => new MalwareScanResult(AvScanOutcome.ThreatQuarantined, "Simulated threat"));

        Assert.False(result.Success);
        Assert.Empty(store.Entries);
        Assert.Single(Directory.GetFiles(paths.QuarantineDir, "*.quarantine"));
    }

    [Fact]
    public void ImportsCleanPngAndPreservesOriginal()
    {
        var baseDir = Path.Combine(_tempDir, "app2");
        var localAppData = Path.Combine(_tempDir, "local2");
        var paths = new AppPaths(baseDir, localAppData);
        var store = new LibraryStore(paths);

        var srcFile = Path.Combine(_tempDir, "clean.png");
        File.WriteAllBytes(srcFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x03, 0x04]);

        var result = WallpaperImporter.ImportFile(
            srcFile,
            paths,
            store,
            _ => new MalwareScanResult(AvScanOutcome.Clean, "Clean"),
            folderName: "AnimePack");

        Assert.True(result.Success);
        Assert.NotNull(result.Entry);
        Assert.Equal("AnimePack", result.Entry!.FolderName);
        Assert.Equal(10, result.Entry.FileSizeBytes);
        Assert.True(File.Exists(srcFile));
        Assert.True(File.Exists(result.Entry.StoredPath));
        Assert.Single(store.Entries);

        var dup = WallpaperImporter.ImportFile(
            srcFile,
            paths,
            store,
            _ => new MalwareScanResult(AvScanOutcome.Clean, "Clean"),
            folderName: "AnimePack");
        Assert.False(dup.Success);
        Assert.True(dup.IsDuplicate);

        store.RemoveFolder("AnimePack");
        Assert.Empty(store.Entries);
    }

    [Fact]
    public void SettingsRoundTripPersistsMonitorModeAndThresholds()
    {
        var baseDir = Path.Combine(_tempDir, "app3");
        var localAppData = Path.Combine(_tempDir, "local3");
        var paths = new AppPaths(baseDir, localAppData);

        var settings = new AppSettings
        {
            FpsCap = 45,
            MonitorMode = MultiMonitorMode.Clone,
            PlaylistEnabled = true,
            PlaylistIntervalMinutes = 30
        };
        settings.Save(paths);

        var loaded = AppSettings.Load(paths);
        Assert.Equal(45, loaded.FpsCap);
        Assert.Equal(MultiMonitorMode.Clone, loaded.MonitorMode);
        Assert.True(loaded.PlaylistEnabled);
        Assert.Equal(30, loaded.PlaylistIntervalMinutes);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
