using System.Text.Json;
using ProjectWall.Core.Ipc;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using Xunit;

namespace ProjectWall.Tests;

public class DashboardAndValidationTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_dash_{Guid.NewGuid():N}");

    public DashboardAndValidationTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void WatchedFolderConfigsSyncAndPersistWithLegacyWatchedFolders()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app"), Path.Combine(_tempDir, "local"));
        var folderA = Path.Combine(_tempDir, "LiveFolder");
        Directory.CreateDirectory(folderA);

        var settings = new AppSettings
        {
            WatchedFolders = [folderA],
            AutoResumeFromBattery = false
        };
        settings.Save(paths);

        var loaded = AppSettings.Load(paths);
        Assert.False(loaded.AutoResumeFromBattery);
        Assert.Single(loaded.WatchedFolderConfigs);
        Assert.Equal("LiveFolder", loaded.WatchedFolderConfigs[0].DisplayName);
        Assert.True(loaded.WatchedFolderConfigs[0].AutoScan);
        Assert.False(loaded.WatchedFolderConfigs[0].IncludeSubfolders);

        loaded.WatchedFolderConfigs[0].DisplayName = "My Custom Name";
        loaded.WatchedFolderConfigs[0].IncludeSubfolders = true;
        loaded.WatchedFolderConfigs[0].AutoScan = false;
        loaded.Save(paths);

        var reloaded = AppSettings.Load(paths);
        Assert.Equal("My Custom Name", reloaded.WatchedFolderConfigs[0].DisplayName);
        Assert.True(reloaded.WatchedFolderConfigs[0].IncludeSubfolders);
        Assert.False(reloaded.WatchedFolderConfigs[0].AutoScan);
        Assert.Single(reloaded.WatchedFolders);
    }

    [Fact]
    public void ValidationHistoryAndPersistentWarningsSurviveReloads()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app_vh"), Path.Combine(_tempDir, "local_vh"));
        using var store = new LibraryStore(paths);

        var cleanFile = Path.Combine(_tempDir, "ok.png");
        File.WriteAllBytes(cleanFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02]);
        WallpaperImporter.ImportFile(cleanFile, paths, store, _ => new MalwareScanResult(AvScanOutcome.Clean, "Clean"));

        var badFile = Path.Combine(_tempDir, "bad.exe");
        File.WriteAllBytes(badFile, [0x4D, 0x5A, 0x90, 0x00]);
        WallpaperImporter.ImportFile(badFile, paths, store);

        var threatFile = Path.Combine(_tempDir, "suspect.png");
        File.WriteAllBytes(threatFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x09, 0x08]);
        WallpaperImporter.ImportFile(threatFile, paths, store, _ => new MalwareScanResult(AvScanOutcome.ThreatQuarantined, "Simulated threat"));

        using var hist = new ValidationHistoryStore(paths);
        var events = hist.GetValidationEvents();
        Assert.Equal(3, events.Count);
        Assert.Equal(1, events.Count(e => e.Result == ValidationResultKind.Clean));
        Assert.Equal(1, events.Count(e => e.Result == ValidationResultKind.Rejected));
        Assert.Equal(1, events.Count(e => e.Result == ValidationResultKind.Quarantined));
        Assert.NotNull(hist.GetLastSuccessfulScanUtc());

        var warnings = hist.GetWarnings();
        Assert.NotEmpty(warnings);

        // Reloading via a fresh store instance must preserve warnings.
        using var histReloaded = new ValidationHistoryStore(paths);
        Assert.Equal(warnings.Count, histReloaded.GetWarnings().Count);

        histReloaded.AcknowledgeWarning(warnings[0].Id);
        Assert.Equal(warnings.Count - 1, histReloaded.GetWarnings().Count);
    }

    [Fact]
    public void QuarantineInspectRestoreAndDeleteWorkSafely()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app_q"), Path.Combine(_tempDir, "local_q"));
        using var store = new LibraryStore(paths);

        var suspectFile = Path.Combine(_tempDir, "quarantine_test.png");
        byte[] pngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x12, 0x34];
        File.WriteAllBytes(suspectFile, pngBytes);

        WallpaperImporter.ImportFile(
            suspectFile,
            paths,
            store,
            _ => new MalwareScanResult(AvScanOutcome.ThreatQuarantined, "Flagged during import"));

        using var hist = new ValidationHistoryStore(paths);
        var quarantined = hist.ListQuarantinedFiles();
        Assert.Single(quarantined);
        var sha = quarantined[0].Sha256;

        var inspect = hist.InspectQuarantinedFile(sha);
        Assert.True(inspect.Ok);
        Assert.True(inspect.HashVerified);
        Assert.Equal("quarantine_test.png", inspect.OriginalFileName);
        Assert.Contains("89 50 4E 47", inspect.HeaderHexPreview);

        // Path traversal / invalid IDs must be rejected.
        Assert.False(hist.InspectQuarantinedFile("..\\..\\secret").Ok);
        Assert.False(hist.DeleteQuarantinedFile("..\\..\\secret").Ok);

        // Restore blocked if scanner still reports threat.
        var blockedRestore = hist.RestoreQuarantinedFile(
            sha,
            store,
            _ => new MalwareScanResult(AvScanOutcome.ThreatQuarantined, "Still flagged"));
        Assert.False(blockedRestore.Ok);
        Assert.Single(hist.ListQuarantinedFiles());

        // Restore succeeds when scanner confirms clean.
        var okRestore = hist.RestoreQuarantinedFile(
            sha,
            store,
            _ => new MalwareScanResult(AvScanOutcome.Clean, "Clean"));
        Assert.True(okRestore.Ok);
        Assert.NotNull(okRestore.RestoredEntry);
        Assert.Empty(hist.ListQuarantinedFiles());
        Assert.Single(store.Entries);

        // Test permanent delete on another quarantined file.
        var deleteTarget = Path.Combine(_tempDir, "delete_me.png");
        File.WriteAllBytes(deleteTarget, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x55, 0x66]);
        WallpaperImporter.ImportFile(deleteTarget, paths, store, _ => new MalwareScanResult(AvScanOutcome.ThreatQuarantined, "Threat"));
        var q2 = hist.ListQuarantinedFiles();
        Assert.Single(q2);
        Assert.True(hist.DeleteQuarantinedFile(q2[0].Sha256).Ok);
        Assert.Empty(hist.ListQuarantinedFiles());
    }

    [Fact]
    public void ExtendedRendererDiagnosticsRoundTripsCleanly()
    {
        var now = DateTimeOffset.UtcNow;
        var diag = new RendererDiagnostics(
            "Paused",
            42.5,
            "Blue Lightning Dragon",
            "None",
            30,
            false,
            CurrentFps: 0,
            UptimeSeconds: 125,
            Engine: "Direct3D 11 + HLSL Shader",
            PauseReason: "Intentional: Paused by user",
            LastRestartUtc: now,
            ErrorHistory: ["2026-12-29 12:00:00 — Minor shader warning"]);

        var json = JsonSerializer.Serialize(diag);
        var parsed = JsonSerializer.Deserialize<RendererDiagnostics>(json);
        Assert.NotNull(parsed);
        Assert.Equal("Direct3D 11 + HLSL Shader", parsed!.Engine);
        Assert.Equal("Intentional: Paused by user", parsed.PauseReason);
        Assert.Equal(125, parsed.UptimeSeconds);
        Assert.Single(parsed.ErrorHistory!);
    }

    [Fact]
    public void FolderWatcherServiceSupportsSubfoldersAndManualOnlyMode()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app_fw"), Path.Combine(_tempDir, "local_fw"));
        using var store = new LibraryStore(paths);
        using var watcher = new FolderWatcherService(paths, store);

        var dir1 = Path.Combine(_tempDir, "AutoSub");
        var dir2 = Path.Combine(_tempDir, "ManualOnly");
        Directory.CreateDirectory(dir1);
        Directory.CreateDirectory(dir2);

        watcher.UpdateFolders(
        [
            new WatchedFolderConfig { Path = dir1, DisplayName = "AutoSub", IncludeSubfolders = true, AutoScan = true },
            new WatchedFolderConfig { Path = dir2, DisplayName = "ManualOnly", IncludeSubfolders = false, AutoScan = false }
        ]);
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
