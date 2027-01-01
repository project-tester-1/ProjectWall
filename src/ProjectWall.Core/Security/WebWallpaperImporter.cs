using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Media;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Security;

public static class WebWallpaperImporter
{
    public const long MaxSingleFileBytes = 50L * 1024 * 1024;
    public const long MaxTotalBundleBytes = 250L * 1024 * 1024;
    public const int MaxBundleFileCount = 2000;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".html", ".htm", ".css", ".js", ".json",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg",
        ".woff", ".woff2", ".ttf", ".otf",
        ".mp3", ".wav", ".ogg", ".webm", ".mp4",
        ".txt", ".glsl", ".frag", ".vert", ".md"
    };

    public static bool IsWebWallpaperFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            return false;

        if (File.Exists(Path.Combine(folderPath, "index.html")))
            return true;

        var projectJson = Path.Combine(folderPath, "project.json");
        if (!File.Exists(projectJson))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(projectJson));
            if (doc.RootElement.TryGetProperty("type", out var typeProp) &&
                string.Equals(typeProp.GetString(), "web", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch
        {
        }

        return false;
    }

    public static WebWallpaperImportResult ImportFolder(
        AppPaths paths,
        WebWallpaperStore store,
        string sourceFolder,
        bool allowUnscanned = false)
    {
        paths.EnsureDirectoriesExist();

        if (string.IsNullOrWhiteSpace(sourceFolder) ||
            sourceFolder.StartsWith(@"\\", StringComparison.Ordinal) ||
            !Directory.Exists(sourceFolder) ||
            WallpaperValidator.HasReparsePointInHierarchy(sourceFolder))
        {
            return new WebWallpaperImportResult(false, "Invalid, UNC, or reparse-point web wallpaper folder.");
        }

        var canonicalSource = Path.GetFullPath(sourceFolder);
        var title = Path.GetFileName(canonicalSource.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var entryRelPath = "index.html";
        string? previewRelPath = null;

        var projectJsonPath = Path.Combine(canonicalSource, "project.json");
        if (File.Exists(projectJsonPath))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(projectJsonPath));
                var root = doc.RootElement;
                if (root.TryGetProperty("type", out var typeEl))
                {
                    var wpType = typeEl.GetString();
                    if (!string.IsNullOrWhiteSpace(wpType) &&
                        !string.Equals(wpType, "web", StringComparison.OrdinalIgnoreCase))
                    {
                        return new WebWallpaperImportResult(false, $"Unsupported project.json type '{wpType}'. Only 'web' bundles are supported.");
                    }
                }

                if (root.TryGetProperty("title", out var titleEl) && !string.IsNullOrWhiteSpace(titleEl.GetString()))
                    title = titleEl.GetString()!.Trim();

                if (root.TryGetProperty("file", out var fileEl) && !string.IsNullOrWhiteSpace(fileEl.GetString()))
                    entryRelPath = fileEl.GetString()!.Trim().Replace('/', Path.DirectorySeparatorChar);

                if (root.TryGetProperty("preview", out var previewEl) && !string.IsNullOrWhiteSpace(previewEl.GetString()))
                    previewRelPath = previewEl.GetString()!.Trim().Replace('/', Path.DirectorySeparatorChar);
            }
            catch
            {
                return new WebWallpaperImportResult(false, "Malformed project.json metadata.");
            }
        }

        var entryFull = Path.GetFullPath(Path.Combine(canonicalSource, entryRelPath));
        if (!entryFull.StartsWith(canonicalSource + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(entryFull))
        {
            return new WebWallpaperImportResult(false, $"Web entry file '{entryRelPath}' was not found inside the folder.");
        }

        var stagedFiles = new List<(string SourcePath, string RelativePath, long Length)>();
        long totalBytes = 0;

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(canonicalSource, "*", SearchOption.AllDirectories))
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    return new WebWallpaperImportResult(false, "Reparse points/symlinks are not permitted inside web wallpaper bundles.");
            }

            foreach (var file in Directory.EnumerateFiles(canonicalSource, "*", SearchOption.AllDirectories))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    return new WebWallpaperImportResult(false, "Reparse points/symlinks are not permitted inside web wallpaper bundles.");

                var ext = Path.GetExtension(file);
                if (!AllowedExtensions.Contains(ext))
                    return new WebWallpaperImportResult(false, $"Blocked unsupported or executable file type '{ext}' ({Path.GetFileName(file)}).");

                var info = new FileInfo(file);
                if (info.Length > MaxSingleFileBytes)
                    return new WebWallpaperImportResult(false, $"File '{Path.GetFileName(file)}' exceeds 50 MB limit.");

                totalBytes += info.Length;
                if (totalBytes > MaxTotalBundleBytes)
                    return new WebWallpaperImportResult(false, "Web wallpaper bundle exceeds 250 MB total size limit.");

                var rel = Path.GetRelativePath(canonicalSource, file);
                stagedFiles.Add((file, rel, info.Length));
                if (stagedFiles.Count > MaxBundleFileCount)
                    return new WebWallpaperImportResult(false, "Web wallpaper bundle exceeds maximum file count.");
            }
        }
        catch (Exception ex)
        {
            return new WebWallpaperImportResult(false, $"Failed to inspect web wallpaper folder: {ex.Message}");
        }

        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{canonicalSource}|{title}")))[..16].ToLowerInvariant();
        var stageDir = Path.Combine(paths.StagingDir, $"web_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(stageDir);
            foreach (var (src, rel, _) in stagedFiles)
            {
                var dest = Path.Combine(stageDir, rel);
                var destParent = Path.GetDirectoryName(dest);
                if (!string.IsNullOrWhiteSpace(destParent))
                    Directory.CreateDirectory(destParent);
                File.Copy(src, dest, overwrite: true);
            }

            var scan = LocalMalwareScanner.ScanDirectory(stageDir);
            var bundleHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{id}|{totalBytes}|{stagedFiles.Count}"))).ToLowerInvariant();
            if (scan.Outcome == AvScanOutcome.ThreatQuarantined)
            {
                TryDeleteDirectory(stageDir);
                ValidationHistoryStore.RecordEvent(paths, title, ValidationResultKind.Quarantined, scan.Outcome, scan.Message, bundleHash, totalBytes, "WebBundle");
                return new WebWallpaperImportResult(false, $"Blocked by Windows Defender: {scan.Message}");
            }

            if (scan.Outcome == AvScanOutcome.ScannerUnavailable && !allowUnscanned)
            {
                TryDeleteDirectory(stageDir);
                ValidationHistoryStore.RecordEvent(paths, title, ValidationResultKind.Rejected, scan.Outcome, scan.Message, bundleHash, totalBytes, "WebBundle");
                return new WebWallpaperImportResult(false, $"Import blocked by security policy: {scan.Message}");
            }

            var targetDir = Path.Combine(paths.WebWallpapersDir, id);
            TryDeleteDirectory(targetDir);
            Directory.Move(stageDir, targetDir);

            string? cachedPreview = null;
            if (!string.IsNullOrWhiteSpace(previewRelPath))
            {
                var previewSrc = Path.GetFullPath(Path.Combine(targetDir, previewRelPath));
                if (previewSrc.StartsWith(targetDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(previewSrc))
                {
                    var prevExt = Path.GetExtension(previewSrc).ToLowerInvariant();
                    if (prevExt is ".gif" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp")
                    {
                        cachedPreview = Path.Combine(paths.ThumbnailsDir, $"web_{id}{prevExt}");
                        File.Copy(previewSrc, cachedPreview, overwrite: true);
                    }
                }
            }

            var entry = new WebWallpaperEntry(
                Id: id,
                Name: title,
                RootDir: targetDir,
                EntryFile: entryRelPath.Replace('\\', '/'),
                PreviewImagePath: cachedPreview,
                TotalSizeBytes: totalBytes,
                FileCount: stagedFiles.Count,
                ImportedAtUtc: DateTimeOffset.UtcNow,
                ScanOutcome: scan.Outcome,
                ScanNote: scan.Message);

            store.AddOrUpdate(entry);
            ValidationHistoryStore.RecordEvent(paths, title, ValidationResultKind.Clean, scan.Outcome, scan.Message, bundleHash, totalBytes, "WebBundle");
            return new WebWallpaperImportResult(true, $"Imported '{title}' ({stagedFiles.Count} files).", entry);
        }
        catch (Exception ex)
        {
            TryDeleteDirectory(stageDir);
            return new WebWallpaperImportResult(false, $"Web wallpaper import failed: {ex.Message}");
        }
    }

    private static void TryDeleteDirectory(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
        catch
        {
        }
    }
}
