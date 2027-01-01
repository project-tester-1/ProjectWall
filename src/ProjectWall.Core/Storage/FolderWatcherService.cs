using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Storage;

public sealed class FolderWatcherService : IDisposable
{
    private readonly AppPaths _paths;
    private readonly LibraryStore _store;
    private readonly List<(FileSystemWatcher Watcher, WatchedFolderConfig Config)> _watchers = [];
    private readonly Lock _lock = new();
    private bool _disposed;

    public event Action<ImportResult>? FileImported;

    public FolderWatcherService(AppPaths paths, LibraryStore store)
    {
        _paths = paths;
        _store = store;
    }

    public void UpdateFolders(IEnumerable<string> folders)
    {
        UpdateFolders(folders.Select(f => new WatchedFolderConfig
        {
            Path = f,
            DisplayName = AppSettings.GetDefaultFolderDisplayName(f),
            IncludeSubfolders = false,
            AutoScan = true
        }));
    }

    public void UpdateFolders(IEnumerable<WatchedFolderConfig> folders)
    {
        lock (_lock)
        {
            ClearWatchers();
            if (_disposed)
                return;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in folders)
            {
                if (folder is null || !folder.AutoScan || string.IsNullOrWhiteSpace(folder.Path))
                    continue;
                if (!seen.Add(folder.Path) || !Directory.Exists(folder.Path))
                    continue;

                var watcher = new FileSystemWatcher(folder.Path)
                {
                    IncludeSubdirectories = folder.IncludeSubfolders,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.LastWrite,
                    EnableRaisingEvents = true
                };
                watcher.Created += OnFileChanged;
                watcher.Renamed += OnFileChanged;
                _watchers.Add((watcher, folder));
            }
        }
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        string? folderDisplayName = null;
        lock (_lock)
        {
            if (sender is FileSystemWatcher fsw)
            {
                var match = _watchers.FirstOrDefault(w => ReferenceEquals(w.Watcher, fsw));
                folderDisplayName = match.Config?.DisplayName;
            }
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (!await WaitForFileReadyAsync(e.FullPath).ConfigureAwait(false))
                    return;

                if (_disposed || !File.Exists(e.FullPath))
                    return;

                var allowUnscanned = AppSettings.Load(_paths).AllowUnscannedImports;
                var result = WallpaperImporter.ImportFile(e.FullPath, _paths, _store, folderName: folderDisplayName, allowUnscannedImports: allowUnscanned);
                FileImported?.Invoke(result);
            }
            catch
            {
                // Ignore transient file-watcher races or disposed-state errors.
            }
        });
    }

    private async Task<bool> WaitForFileReadyAsync(string fullPath)
    {
        long previousSize = -1;
        for (var attempt = 0; attempt < 12; attempt++)
        {
            if (_disposed)
                return false;

            try
            {
                if (!File.Exists(fullPath))
                {
                    await Task.Delay(150).ConfigureAwait(false);
                    continue;
                }

                using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.None);
                var currentSize = fs.Length;
                if (currentSize > 0 && currentSize == previousSize)
                    return true;

                previousSize = currentSize;
            }
            catch (IOException)
            {
                previousSize = -1;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            await Task.Delay(150).ConfigureAwait(false);
        }

        return false;
    }

    private void ClearWatchers()
    {
        foreach (var (w, _) in _watchers)
        {
            w.EnableRaisingEvents = false;
            w.Created -= OnFileChanged;
            w.Renamed -= OnFileChanged;
            w.Dispose();
        }
        _watchers.Clear();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            ClearWatchers();
        }
    }
}
