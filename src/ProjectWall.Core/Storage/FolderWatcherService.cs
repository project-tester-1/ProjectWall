using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Storage;

public sealed class FolderWatcherService : IDisposable
{
    private readonly AppPaths _paths;
    private readonly LibraryStore _store;
    private readonly List<FileSystemWatcher> _watchers = [];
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
        lock (_lock)
        {
            ClearWatchers();
            if (_disposed)
                return;

            foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                    continue;

                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.LastWrite,
                    EnableRaisingEvents = true
                };
                watcher.Created += OnFileChanged;
                watcher.Renamed += OnFileChanged;
                _watchers.Add(watcher);
            }
        }
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        _ = Task.Run(async () =>
        {
            // Brief delay allows browser/copy operations to release the file lock.
            await Task.Delay(400).ConfigureAwait(false);
            if (_disposed || !File.Exists(e.FullPath))
                return;

            var allowUnscanned = AppSettings.Load(_paths).AllowUnscannedImports;
            var result = WallpaperImporter.ImportFile(e.FullPath, _paths, _store, allowUnscannedImports: allowUnscanned);
            FileImported?.Invoke(result);
        });
    }

    private void ClearWatchers()
    {
        foreach (var w in _watchers)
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
