using System.Security.Cryptography;
using System.Text;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using Xunit;

namespace ProjectWall.Tests;

public class StorageAndRetentionTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_ret_{Guid.NewGuid():N}");

    public StorageAndRetentionTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void RemoveDeletesStoredMediaFileAndCachedThumbnail()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app1"), Path.Combine(_tempDir, "local1"));
        using var store = new LibraryStore(paths);

        var mediaFile = Path.Combine(paths.LibraryDir, "id1_sample.png");
        var thumbFile = Path.Combine(paths.ThumbnailsDir, "id1.png");
        File.WriteAllBytes(mediaFile, [0x89, 0x50, 0x4E, 0x47]);
        File.WriteAllBytes(thumbFile, [0x89, 0x50, 0x4E, 0x47]);

        store.AddOrUpdate(new LibraryEntry(
            Id: "id1",
            DisplayName: "sample.png",
            StoredPath: mediaFile,
            Sha256: "abc1",
            IsVideo: false,
            ScanOutcome: AvScanOutcome.Clean,
            ImportedAtUtc: DateTimeOffset.UtcNow));

        store.Remove("id1");

        Assert.Empty(store.Entries);
        Assert.False(File.Exists(mediaFile));
        Assert.False(File.Exists(thumbFile));
    }

    [Fact]
    public void RemoveIgnoresMissingOrLockedFilesAndRemovesEntry()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app2"), Path.Combine(_tempDir, "local2"));
        using var store = new LibraryStore(paths);

        var lockedFile = Path.Combine(paths.LibraryDir, "id2_locked.png");
        File.WriteAllBytes(lockedFile, [0x89, 0x50, 0x4E, 0x47]);

        store.AddOrUpdate(new LibraryEntry(
            Id: "id2",
            DisplayName: "locked.png",
            StoredPath: lockedFile,
            Sha256: "abc2",
            IsVideo: false,
            ScanOutcome: AvScanOutcome.Clean,
            ImportedAtUtc: DateTimeOffset.UtcNow));

        using var lockStream = new FileStream(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None);
        store.Remove("id2");

        Assert.Empty(store.Entries);
    }

    [Fact]
    public void RemoveFolderDeletesOnlyFolderMediaAndThumbnails()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app3"), Path.Combine(_tempDir, "local3"));
        using var store = new LibraryStore(paths);

        var f1 = Path.Combine(paths.LibraryDir, "f1_a.png");
        var t1 = Path.Combine(paths.ThumbnailsDir, "f1.png");
        var f2 = Path.Combine(paths.LibraryDir, "f2_b.png");
        var t2 = Path.Combine(paths.ThumbnailsDir, "f2.png");
        File.WriteAllBytes(f1, [1]);
        File.WriteAllBytes(t1, [1]);
        File.WriteAllBytes(f2, [2]);
        File.WriteAllBytes(t2, [2]);

        store.AddOrUpdate(new LibraryEntry("f1", "a.png", f1, "sha1", false, AvScanOutcome.Clean, DateTimeOffset.UtcNow, FolderName: "Anime"));
        store.AddOrUpdate(new LibraryEntry("f2", "b.png", f2, "sha2", false, AvScanOutcome.Clean, DateTimeOffset.UtcNow, FolderName: "Nature"));

        store.RemoveFolder("Anime");

        Assert.Single(store.Entries);
        Assert.Equal("f2", store.Entries[0].Id);
        Assert.False(File.Exists(f1));
        Assert.False(File.Exists(t1));
        Assert.True(File.Exists(f2));
        Assert.True(File.Exists(t2));
    }

    [Fact]
    public async Task ThrowsTimeoutExceptionWhenCrossProcessMutexIsHeld()
    {
        var paths = new AppPaths(Path.Combine(_tempDir, "app4"), Path.Combine(_tempDir, "local4"));
        using var store = new LibraryStore(paths, lockTimeout: TimeSpan.FromMilliseconds(80));

        var configFile = Path.Combine(paths.ConfigDir, "library.json");
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(configFile.ToLowerInvariant())))[..16];
        var mutexName = $@"Local\ProjectWall.LibraryStore.{keyHash}";

        using var heldEvent = new ManualResetEventSlim(false);
        using var releaseEvent = new ManualResetEventSlim(false);
        var holderTask = Task.Run(() =>
        {
            using var externalMutex = new Mutex(false, mutexName);
            externalMutex.WaitOne();
            try
            {
                heldEvent.Set();
                releaseEvent.Wait(TimeSpan.FromSeconds(5));
            }
            finally
            {
                externalMutex.ReleaseMutex();
            }
        });

        try
        {
            Assert.True(heldEvent.Wait(TimeSpan.FromSeconds(2)));
            Assert.Throws<TimeoutException>(() => store.Load());
        }
        finally
        {
            releaseEvent.Set();
            await holderTask.WaitAsync(TimeSpan.FromSeconds(2));
        }
    }

    [Fact]
    public void RotateLogIfNeededRotatesAndCapsFiles()
    {
        var logDir = Path.Combine(_tempDir, "logs");
        Directory.CreateDirectory(logDir);
        var logPath = Path.Combine(logDir, "security.log");

        for (var i = 0; i < 5; i++)
        {
            File.WriteAllText(logPath, new string((char)('A' + i), 128));
            WallpaperImporter.RotateLogIfNeeded(logPath, maxBytes: 100, maxRotatedFiles: 3);
        }

        Assert.False(File.Exists(logPath));
        Assert.True(File.Exists($"{logPath}.1"));
        Assert.True(File.Exists($"{logPath}.2"));
        Assert.True(File.Exists($"{logPath}.3"));
        Assert.False(File.Exists($"{logPath}.4"));
        Assert.Equal(new string('E', 128), File.ReadAllText($"{logPath}.1"));
    }

    [Fact]
    public void EnforceQuarantineCapRemovesOldestFiles()
    {
        var qDir = Path.Combine(_tempDir, "quarantine");
        Directory.CreateDirectory(qDir);

        var now = DateTime.UtcNow;
        for (var i = 0; i < 5; i++)
        {
            var file = Path.Combine(qDir, $"sample_{i}.quarantine");
            File.WriteAllBytes(file, new byte[64]);
            File.SetLastWriteTimeUtc(file, now.AddMinutes(i));
        }

        WallpaperImporter.EnforceQuarantineCap(qDir, maxFiles: 3, maxTotalBytes: 1024);

        var remaining = Directory.GetFiles(qDir, "*.quarantine").Select(Path.GetFileName).OrderBy(n => n).ToList();
        Assert.Equal(["sample_2.quarantine", "sample_3.quarantine", "sample_4.quarantine"], remaining);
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
