using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Media;

namespace ProjectWall.Core.Storage;

public sealed class WebWallpaperStore : IDisposable
{
    private readonly AppPaths _paths;
    private readonly string _storePath;
    private readonly Mutex _crossProcessMutex;
    private readonly object _sync = new();
    private readonly List<WebWallpaperEntry> _entries = [];

    public WebWallpaperStore(AppPaths paths)
    {
        _paths = paths;
        _paths.EnsureDirectoriesExist();
        _storePath = Path.Combine(paths.ConfigDir, "web_wallpapers.json");
        var keyHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(_storePath).ToLowerInvariant())))[..16];
        _crossProcessMutex = new Mutex(false, $@"Local\ProjectWall.WebWallpapers.{keyHash}");
        Load();
    }

    public IReadOnlyList<WebWallpaperEntry> Entries
    {
        get
        {
            lock (_sync)
                return _entries.ToList();
        }
    }

    public WebWallpaperEntry? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        lock (_sync)
            return _entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public void Load()
    {
        WithLock(() =>
        {
            lock (_sync)
            {
                _entries.Clear();
                if (!File.Exists(_storePath))
                    return;

                try
                {
                    var json = File.ReadAllText(_storePath);
                    var loaded = JsonSerializer.Deserialize<List<WebWallpaperEntry>>(json);
                    if (loaded is not null)
                        _entries.AddRange(loaded);
                }
                catch
                {
                }
            }
        });
    }

    public void AddOrUpdate(WebWallpaperEntry entry)
    {
        WithLock(() =>
        {
            lock (_sync)
            {
                LoadUnlocked();
                var idx = _entries.FindIndex(e => string.Equals(e.Id, entry.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                    _entries[idx] = entry;
                else
                    _entries.Add(entry);
                SaveUnlocked();
            }
        });
    }

    public void Remove(string id)
    {
        WebWallpaperEntry? removed = null;
        WithLock(() =>
        {
            lock (_sync)
            {
                LoadUnlocked();
                var idx = _entries.FindIndex(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    removed = _entries[idx];
                    _entries.RemoveAt(idx);
                    SaveUnlocked();
                }
            }
        });

        if (removed is not null)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(removed.RootDir) && Directory.Exists(removed.RootDir))
                    Directory.Delete(removed.RootDir, recursive: true);
            }
            catch
            {
            }

            try
            {
                if (!string.IsNullOrWhiteSpace(removed.PreviewImagePath) && File.Exists(removed.PreviewImagePath))
                    File.Delete(removed.PreviewImagePath);
            }
            catch
            {
            }
        }
    }

    private void LoadUnlocked()
    {
        _entries.Clear();
        if (!File.Exists(_storePath))
            return;

        try
        {
            var json = File.ReadAllText(_storePath);
            var loaded = JsonSerializer.Deserialize<List<WebWallpaperEntry>>(json);
            if (loaded is not null)
                _entries.AddRange(loaded);
        }
        catch
        {
        }
    }

    private void SaveUnlocked()
    {
        var tempPath = Path.Combine(_paths.ConfigDir, $"web_wallpapers.{Guid.NewGuid():N}.tmp");
        var json = JsonSerializer.Serialize(_entries, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _storePath, overwrite: true);
    }

    private void WithLock(Action action)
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

        if (!acquired)
            throw new TimeoutException("Timed out waiting for WebWallpaperStore cross-process mutex.");

        try
        {
            action();
        }
        finally
        {
            try { _crossProcessMutex.ReleaseMutex(); } catch { }
        }
    }

    public void Dispose() => _crossProcessMutex.Dispose();
}
