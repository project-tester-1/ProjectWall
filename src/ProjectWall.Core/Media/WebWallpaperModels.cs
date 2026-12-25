using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Media;

public sealed record WebWallpaperEntry(
    string Id,
    string Name,
    string RootDir,
    string EntryFile,
    string? PreviewImagePath,
    long TotalSizeBytes,
    int FileCount,
    DateTimeOffset ImportedAtUtc,
    AvScanOutcome ScanOutcome,
    string ScanNote);

public sealed record WebWallpaperImportResult(
    bool Success,
    string Message,
    WebWallpaperEntry? Entry = null);
