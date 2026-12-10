using System.Diagnostics;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using Xunit;

namespace ProjectWall.Tests;

public class ImportSecurityIntegrityTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_sec_{Guid.NewGuid():N}");

    public ImportSecurityIntegrityTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void BlocksImportWhenScannerUnavailableAndPolicyIsStrict()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app1"), Path.Combine(_tempDir, "local1"));
        using var store = new LibraryStore(paths);

        var srcFile = Path.Combine(_tempDir, "img1.png");
        File.WriteAllBytes(srcFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02]);

        var result = WallpaperImporter.ImportFile(
            srcFile,
            paths,
            store,
            _ => new MalwareScanResult(AvScanOutcome.ScannerUnavailable, "Defender unavailable"),
            allowUnscannedImports: false);

        Assert.False(result.Success);
        Assert.Empty(store.Entries);
        Assert.Empty(Directory.GetFiles(paths.LibraryDir));
        Assert.Empty(Directory.GetFiles(paths.StagingDir));
    }

    [Fact]
    public void AllowsUnscannedImportOnlyWhenExplicitlyEnabledAndPreservesUnscannedStatus()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app2"), Path.Combine(_tempDir, "local2"));
        using var store = new LibraryStore(paths);

        var srcFile = Path.Combine(_tempDir, "img2.png");
        File.WriteAllBytes(srcFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x03, 0x04]);

        var result = WallpaperImporter.ImportFile(
            srcFile,
            paths,
            store,
            _ => new MalwareScanResult(AvScanOutcome.ScannerUnavailable, "Defender unavailable"),
            allowUnscannedImports: true);

        Assert.True(result.Success);
        Assert.NotNull(result.Entry);
        Assert.Equal(AvScanOutcome.ScannerUnavailable, result.Entry!.ScanOutcome);
        Assert.Single(store.Entries);
    }

    [Fact]
    public void StagedImportPreventsSourceFileReplacementToctou()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app3"), Path.Combine(_tempDir, "local3"));
        using var store = new LibraryStore(paths);

        byte[] originalPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x10, 0x20];
        var srcFile = Path.Combine(_tempDir, "toctou.png");
        File.WriteAllBytes(srcFile, originalPng);

        var result = WallpaperImporter.ImportFile(
            srcFile,
            paths,
            store,
            stagedFile =>
            {
                // Swap source file during scan; staged bytes must remain unaffected.
                Assert.NotEqual(Path.GetFullPath(srcFile), Path.GetFullPath(stagedFile));
                File.WriteAllBytes(srcFile, [0x4D, 0x5A, 0x90, 0x00]);
                return new MalwareScanResult(AvScanOutcome.Clean, "Clean");
            });

        Assert.True(result.Success);
        Assert.NotNull(result.Entry);
        Assert.Equal(originalPng, File.ReadAllBytes(result.Entry!.StoredPath));
        Assert.Empty(Directory.GetFiles(paths.StagingDir));
    }

    [Fact]
    public async Task LibraryStorePreservesAllConcurrentUpdatesAcrossInstances()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app4"), Path.Combine(_tempDir, "local4"));
        using var storeA = new LibraryStore(paths);
        using var storeB = new LibraryStore(paths);

        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(() =>
        {
            var targetStore = i % 2 == 0 ? storeA : storeB;
            var sha = $"{i:D64}";
            targetStore.AddOrUpdate(new LibraryEntry(
                $"id_{i}",
                $"wall_{i}.png",
                $"wall_{i}.png",
                sha,
                false,
                AvScanOutcome.Clean,
                DateTimeOffset.UtcNow));
        })).ToArray();

        await Task.WhenAll(tasks);

        storeA.Load();
        Assert.Equal(20, storeA.Entries.Count);
    }

    [Fact]
    public void RejectsFileAccessedThroughDirectoryJunctionReparsePoint()
    {
        var realDir = Path.Combine(_tempDir, "real_dir");
        var junctionDir = Path.Combine(_tempDir, "junction_dir");
        Directory.CreateDirectory(realDir);

        var realFile = Path.Combine(realDir, "pic.png");
        File.WriteAllBytes(realFile, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x05, 0x06]);

        using var proc = Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c mklink /J \"{junctionDir}\" \"{realDir}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        });
        proc?.WaitForExit(5000);

        if (!Directory.Exists(junctionDir))
            return;

        var junctionFile = Path.Combine(junctionDir, "pic.png");
        var validation = WallpaperValidator.ValidateFile(junctionFile);

        Assert.False(validation.IsValid);
        Assert.Equal(ValidationStatus.InvalidPath, validation.Status);
    }

    public void Dispose()
    {
        var junctionDir = Path.Combine(_tempDir, "junction_dir");
        if (Directory.Exists(junctionDir))
        {
            try { Directory.Delete(junctionDir, recursive: false); } catch { }
        }

        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
