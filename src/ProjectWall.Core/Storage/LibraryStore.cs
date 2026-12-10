using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ProjectWall.Core.Storage;

public enum AvScanOutcome
{
    Clean,
    ThreatQuarantined,
    ScannerUnavailable
}

public sealed record LibraryEntry(
    string Id,
    string DisplayName,
    string StoredPath,
    string Sha256,
    bool IsVideo,
    AvScanOutcome ScanOutcome,
    DateTimeOffset ImportedAtUtc,
    string? FolderName = null,
    long FileSizeBytes = 0,
    int Width = 0,
    int Height = 0);

public sealed class LibraryStore : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly Mutex _crossProcessMutex;
    private readonly Lock _inProcessLock = new();
    private List<LibraryEntry> _entries = [];
    private bool _disposed;

    public IReadOnlyList<LibraryEntry> Entries
    {
        get
        {
            lock (_inProcessLock)
            {
                return _entries.ToList();
            }
        }
    }

    public LibraryStore(AppPaths paths)
    {
        paths.EnsureDirectoriesExist();
        _filePath = Path.Combine(paths.ConfigDir, "library.json");
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_filePath.ToLowerInvariant())))[..16];
        _crossProcessMutex = new Mutex(false, $@"Local\ProjectWall.LibraryStore.{keyHash}");
        Load();
    }

    public void Load()
    {
        WithCrossProcessLock(() =>
        {
            _entries = ReadEntriesFromDisk();
        });
    }

    public bool ContainsSha256(string sha256)
    {
        var found = false;
        WithCrossProcessLock(() =>
        {
            _entries = ReadEntriesFromDisk();
            found = _entries.Any(e => string.Equals(e.Sha256, sha256, StringComparison.OrdinalIgnoreCase));
        });
        return found;
    }

    public void AddOrUpdate(LibraryEntry entry)
    {
        WithCrossProcessLock(() =>
        {
            var latest = ReadEntriesFromDisk();
            latest.RemoveAll(e => string.Equals(e.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase));
            latest.Insert(0, entry);
            WriteEntriesToDisk(latest);
            _entries = latest;
        });
    }

    public void Remove(string id)
    {
        WithCrossProcessLock(() =>
        {
            var latest = ReadEntriesFromDisk();
            latest.RemoveAll(e => string.Equals(e.Id, id, StringComparison.Ordinal));
            WriteEntriesToDisk(latest);
            _entries = latest;
        });
    }

    public void RemoveFolder(string folderName)
    {
        WithCrossProcessLock(() =>
        {
            var latest = ReadEntriesFromDisk();
            latest.RemoveAll(e => string.Equals(e.FolderName, folderName, StringComparison.OrdinalIgnoreCase));
            WriteEntriesToDisk(latest);
            _entries = latest;
        });
    }

    private void WithCrossProcessLock(Action action)
    {
        lock (_inProcessLock)
        {
            var acquired = false;
            try
            {
                acquired = _crossProcessMutex.WaitOne(TimeSpan.FromSeconds(5));
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            try
            {
                action();
            }
            finally
            {
                if (acquired)
                {
                    try { _crossProcessMutex.ReleaseMutex(); } catch { }
                }
            }
        }
    }

    private List<LibraryEntry> ReadEntriesFromDisk()
    {
        try
        {
            if (!File.Exists(_filePath))
                return [];

            using var fs = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            var json = sr.ReadToEnd();
            return JsonSerializer.Deserialize<List<LibraryEntry>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private void WriteEntriesToDisk(List<LibraryEntry> entries)
    {
        var tmp = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(entries, JsonOptions));
        File.Move(tmp, _filePath, overwrite: true);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _crossProcessMutex.Dispose();
    }
}
