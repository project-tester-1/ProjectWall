using System.Security.Cryptography;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Security;

public sealed record ImportResult(bool Success, string Message, LibraryEntry? Entry = null);

public static class WallpaperImporter
{
    public static ImportResult ImportFile(
        string sourcePath,
        AppPaths paths,
        LibraryStore store,
        Func<string, MalwareScanResult>? scannerOverride = null,
        string? folderName = null)
    {
        paths.EnsureDirectoriesExist();

        var validation = WallpaperValidator.ValidateFile(sourcePath);
        if (!validation.IsValid)
            return new ImportResult(false, validation.Reason);

        var canonicalPath = Path.GetFullPath(sourcePath);
        var sha256 = ComputeSha256(canonicalPath);
        var fileSizeBytes = new FileInfo(canonicalPath).Length;

        var scan = (scannerOverride ?? LocalMalwareScanner.ScanFile)(canonicalPath);
        LogSecurityEvent(paths, sha256, scan);

        if (scan.Outcome == AvScanOutcome.ThreatQuarantined)
        {
            var quarantinePath = Path.Combine(paths.QuarantineDir, $"{sha256}.quarantine");
            File.Copy(canonicalPath, quarantinePath, overwrite: true);
            return new ImportResult(false, $"Blocked and quarantined: {scan.Message}");
        }

        var ext = Path.GetExtension(canonicalPath).ToLowerInvariant();
        var id = sha256[..16];
        var safeBase = SanitizeFileName(Path.GetFileNameWithoutExtension(canonicalPath));
        var storedPath = Path.Combine(paths.LibraryDir, $"{id}_{safeBase}{ext}");

        if (!File.Exists(storedPath))
            File.Copy(canonicalPath, storedPath, overwrite: false);

        var entry = new LibraryEntry(
            id,
            Path.GetFileName(canonicalPath),
            storedPath,
            sha256,
            validation.IsVideo,
            scan.Outcome,
            DateTimeOffset.UtcNow,
            folderName,
            fileSizeBytes);

        store.AddOrUpdate(entry);
        return new ImportResult(true, scan.Message, entry);
    }

    private static string ComputeSha256(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hash = SHA256.HashData(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Where(c => !invalid.Contains(c) && c != '.').ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned))
            return "wallpaper";
        return cleaned.Length > 48 ? cleaned[..48] : cleaned;
    }

    private static void LogSecurityEvent(AppPaths paths, string sha256, MalwareScanResult scan)
    {
        try
        {
            var logPath = Path.Combine(paths.LogsDir, "security.log");
            var line = $"{DateTimeOffset.UtcNow:O} sha256={sha256} outcome={scan.Outcome} note={scan.Message}{Environment.NewLine}";
            File.AppendAllText(logPath, line);
        }
        catch
        {
        }
    }
}
