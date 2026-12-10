using System.Buffers.Binary;
using System.Security.Cryptography;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Security;

public sealed record ImportResult(
    bool Success,
    string Message,
    LibraryEntry? Entry = null,
    bool IsDuplicate = false);

public static class WallpaperImporter
{
    public static ImportResult ImportFile(
        string sourcePath,
        AppPaths paths,
        LibraryStore store,
        Func<string, MalwareScanResult>? scannerOverride = null,
        string? folderName = null,
        bool allowUnscannedImports = false)
    {
        paths.EnsureDirectoriesExist();

        var pathCheck = WallpaperValidator.ValidateSourcePath(sourcePath);
        if (!pathCheck.IsValid)
            return new ImportResult(false, pathCheck.Reason);

        var canonicalSource = Path.GetFullPath(sourcePath);
        var ext = Path.GetExtension(canonicalSource).ToLowerInvariant();
        var stagedPath = Path.Combine(paths.StagingDir, $"{Guid.NewGuid():N}.tmp");

        try
        {
            if (!CopyToStagingWithLimit(canonicalSource, stagedPath, WallpaperValidator.DefaultMaxFileSizeBytes, out var fileSizeBytes, out var copyError))
                return new ImportResult(false, copyError);

            // All validation, hashing, scanning, and promotion operate strictly on the staged bytes.
            var contentCheck = WallpaperValidator.ValidateFile(stagedPath, expectedExtensionOverride: ext);
            if (!contentCheck.IsValid)
                return new ImportResult(false, contentCheck.Reason);

            var sha256 = ComputeSha256(stagedPath);
            if (store.ContainsSha256(sha256))
                return new ImportResult(false, "Duplicate file already in library.", IsDuplicate: true);

            var (width, height) = contentCheck.IsVideo ? (0, 0) : TryReadImageDimensions(stagedPath);
            var scan = (scannerOverride ?? LocalMalwareScanner.ScanFile)(stagedPath);
            LogSecurityEvent(paths, sha256, scan);

            if (scan.Outcome == AvScanOutcome.ThreatQuarantined)
            {
                var quarantinePath = Path.Combine(paths.QuarantineDir, $"{sha256}.quarantine");
                File.Move(stagedPath, quarantinePath, overwrite: true);
                return new ImportResult(false, $"Blocked and quarantined: {scan.Message}");
            }

            if (scan.Outcome == AvScanOutcome.ScannerUnavailable && !allowUnscannedImports)
            {
                return new ImportResult(false, $"Blocked: {scan.Message}");
            }

            var id = sha256[..16];
            var safeBase = SanitizeFileName(Path.GetFileNameWithoutExtension(canonicalSource));
            var storedPath = Path.Combine(paths.LibraryDir, $"{id}_{safeBase}{ext}");

            if (!File.Exists(storedPath))
                File.Move(stagedPath, storedPath, overwrite: false);

            var entry = new LibraryEntry(
                id,
                Path.GetFileName(canonicalSource),
                storedPath,
                sha256,
                contentCheck.IsVideo,
                scan.Outcome,
                DateTimeOffset.UtcNow,
                folderName,
                fileSizeBytes,
                width,
                height);

            store.AddOrUpdate(entry);
            return new ImportResult(true, scan.Message, entry);
        }
        finally
        {
            try
            {
                if (File.Exists(stagedPath))
                    File.Delete(stagedPath);
            }
            catch
            {
            }
        }
    }

    private static bool CopyToStagingWithLimit(
        string sourcePath,
        string stagedPath,
        long maxBytes,
        out long totalBytes,
        out string error)
    {
        totalBytes = 0;
        error = string.Empty;
        try
        {
            using var src = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var dst = new FileStream(stagedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            var buffer = new byte[81920];
            int read;
            while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalBytes += read;
                if (totalBytes > maxBytes)
                {
                    error = $"File exceeds {maxBytes / (1024 * 1024)} MB limit.";
                    return false;
                }
                dst.Write(buffer, 0, read);
            }

            if (totalBytes <= 0)
            {
                error = "File is empty.";
                return false;
            }

            return true;
        }
        catch (Exception)
        {
            error = "Unable to stage source file for validation.";
            return false;
        }
    }

    public static (int Width, int Height) TryReadImageDimensions(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> buf = stackalloc byte[32];
            var read = fs.Read(buf);
            if (read >= 24 && buf[0] == 0x89 && buf[1] == 0x50 && buf[2] == 0x4E && buf[3] == 0x47)
            {
                var w = BinaryPrimitives.ReadInt32BigEndian(buf[16..20]);
                var h = BinaryPrimitives.ReadInt32BigEndian(buf[20..24]);
                return (w, h);
            }

            if (read >= 26 && buf[0] == 0x42 && buf[1] == 0x4D)
            {
                var w = BinaryPrimitives.ReadInt32LittleEndian(buf[18..22]);
                var h = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(buf[22..26]));
                return (w, h);
            }

            if (read >= 4 && buf[0] == 0xFF && buf[1] == 0xD8)
            {
                fs.Position = 2;
                Span<byte> seg = stackalloc byte[9];
                while (fs.Read(seg[..2]) == 2)
                {
                    if (seg[0] != 0xFF) break;
                    var marker = seg[1];
                    if (marker is 0xD9 or 0xDA) break;
                    if (fs.Read(seg[..2]) != 2) break;
                    var len = BinaryPrimitives.ReadUInt16BigEndian(seg[..2]);
                    if (marker is >= 0xC0 and <= 0xC3 or >= 0xC5 and <= 0xC7 or >= 0xC9 and <= 0xCB or >= 0xCD and <= 0xCF)
                    {
                        if (fs.Read(seg[..5]) == 5)
                            return (BinaryPrimitives.ReadUInt16BigEndian(seg[3..5]), BinaryPrimitives.ReadUInt16BigEndian(seg[1..3]));
                        break;
                    }
                    if (len < 2) break;
                    fs.Position += len - 2;
                }
            }
        }
        catch
        {
        }

        return (0, 0);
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
