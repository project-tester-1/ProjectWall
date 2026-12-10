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

public sealed class LibraryStore
{
    private readonly string _filePath;
    private List<LibraryEntry> _entries = [];

    public IReadOnlyList<LibraryEntry> Entries => _entries;

    public LibraryStore(AppPaths paths)
    {
        paths.EnsureDirectoriesExist();
        _filePath = Path.Combine(paths.ConfigDir, "library.json");
        Load();
    }

    public void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                _entries = [];
                return;
            }

            var json = File.ReadAllText(_filePath);
            _entries = JsonSerializer.Deserialize<List<LibraryEntry>>(json) ?? [];
        }
        catch
        {
            _entries = [];
        }
    }

    public void AddOrUpdate(LibraryEntry entry)
    {
        _entries.RemoveAll(e => string.Equals(e.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase));
        _entries.Insert(0, entry);
        Save();
    }

    public void Remove(string id)
    {
        _entries.RemoveAll(e => string.Equals(e.Id, id, StringComparison.Ordinal));
        Save();
    }

    public void RemoveFolder(string folderName)
    {
        _entries.RemoveAll(e => string.Equals(e.FolderName, folderName, StringComparison.OrdinalIgnoreCase));
        Save();
    }

    private void Save()
    {
        var tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_entries, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, _filePath, overwrite: true);
    }
}
