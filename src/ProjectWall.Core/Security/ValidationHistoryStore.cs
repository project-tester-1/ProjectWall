using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Security;

public enum ValidationResultKind
{
    Clean,
    Rejected,
    Quarantined
}

public sealed record ValidationEventRecord(
    string Id,
    string FileName,
    ValidationResultKind Result,
    AvScanOutcome? ScanOutcome,
    DateTimeOffset ScanDateUtc,
    string Reason,
    string Sha256,
    long FileSizeBytes = 0,
    string SourceKind = "Media");

public sealed record SecurityWarningRecord(
    string Id,
    DateTimeOffset CreatedAtUtc,
    string Severity,
    string Title,
    string Message,
    bool Acknowledged = false);

public sealed record QuarantineFileInfo(
    string Sha256,
    string OriginalFileName,
    string Reason,
    DateTimeOffset QuarantinedAtUtc,
    long SizeBytes,
    string QuarantineFilePath);

public sealed record QuarantineInspectResult(
    bool Ok,
    string Message,
    string Sha256,
    string OriginalFileName,
    string Reason,
    long SizeBytes,
    DateTimeOffset QuarantinedAtUtc,
    string HeaderHexPreview,
    bool HashVerified);

public sealed record QuarantineActionResult(
    bool Ok,
    string Message,
    LibraryEntry? RestoredEntry = null);

public sealed class ValidationHistoryStore : IDisposable
{
    private const int MaxHistoryRecords = 500;
    private const int MaxWarningRecords = 200;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly AppPaths _paths;
    private readonly string _historyPath;
    private readonly string _warningsPath;
    private readonly Mutex _mutex;
    private bool _disposed;

    public ValidationHistoryStore(AppPaths paths)
    {
        _paths = paths;
        _paths.EnsureDirectoriesExist();
        _historyPath = Path.Combine(paths.ConfigDir, "validation_history.json");
        _warningsPath = Path.Combine(paths.ConfigDir, "security_warnings.json");
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_historyPath.ToLowerInvariant())))[..16];
        _mutex = new Mutex(false, $@"Local\ProjectWall.ValidationHistory.{keyHash}");
    }

    public static void RecordEvent(
        AppPaths paths,
        string fileName,
        ValidationResultKind result,
        AvScanOutcome? scanOutcome,
        string reason,
        string sha256,
        long fileSizeBytes = 0,
        string sourceKind = "Media")
    {
        try
        {
            using var store = new ValidationHistoryStore(paths);
            store.AddValidationEvent(new ValidationEventRecord(
                Id: Guid.NewGuid().ToString("N")[..12],
                FileName: string.IsNullOrWhiteSpace(fileName) ? "unknown" : Path.GetFileName(fileName),
                Result: result,
                ScanOutcome: scanOutcome,
                ScanDateUtc: DateTimeOffset.UtcNow,
                Reason: reason,
                Sha256: sha256,
                FileSizeBytes: fileSizeBytes,
                SourceKind: sourceKind));
        }
        catch
        {
        }
    }

    public void AddValidationEvent(ValidationEventRecord record)
    {
        WithLock(() =>
        {
            var history = ReadList<ValidationEventRecord>(_historyPath);
            history.Insert(0, record);
            if (history.Count > MaxHistoryRecords)
                history.RemoveRange(MaxHistoryRecords, history.Count - MaxHistoryRecords);
            WriteList(_historyPath, history);

            if (record.Result == ValidationResultKind.Quarantined)
            {
                AddWarningInternal(
                    "Critical",
                    "Malicious or suspicious media quarantined",
                    $"{record.FileName}: {record.Reason}");
            }
            else if (record.ScanOutcome == AvScanOutcome.ScannerUnavailable)
            {
                AddWarningInternal(
                    "Warning",
                    "Antivirus scan unavailable during import",
                    $"{record.FileName}: {record.Reason}");
            }
            else if (record.Result == ValidationResultKind.Rejected &&
                     record.Reason.Contains("Executable", StringComparison.OrdinalIgnoreCase))
            {
                AddWarningInternal(
                    "High",
                    "Blocked disguised executable",
                    $"{record.FileName}: {record.Reason}");
            }
        });
    }

    public IReadOnlyList<ValidationEventRecord> GetValidationEvents()
    {
        var result = new List<ValidationEventRecord>();
        WithLock(() =>
        {
            result = ReadList<ValidationEventRecord>(_historyPath);
        });
        return result;
    }

    public DateTimeOffset? GetLastSuccessfulScanUtc()
    {
        DateTimeOffset? latest = null;
        WithLock(() =>
        {
            var history = ReadList<ValidationEventRecord>(_historyPath);
            latest = history
                .Where(e => e.ScanOutcome == AvScanOutcome.Clean && e.Result == ValidationResultKind.Clean)
                .Select(e => (DateTimeOffset?)e.ScanDateUtc)
                .FirstOrDefault();
        });
        return latest;
    }

    public IReadOnlyList<SecurityWarningRecord> GetWarnings(bool includeAcknowledged = false)
    {
        var result = new List<SecurityWarningRecord>();
        WithLock(() =>
        {
            var warnings = ReadList<SecurityWarningRecord>(_warningsPath);
            result = includeAcknowledged
                ? warnings
                : warnings.Where(w => !w.Acknowledged).ToList();
        });
        return result;
    }

    public void AddWarning(string severity, string title, string message)
    {
        WithLock(() => AddWarningInternal(severity, title, message));
    }

    public void AcknowledgeWarning(string id)
    {
        WithLock(() =>
        {
            var warnings = ReadList<SecurityWarningRecord>(_warningsPath);
            var idx = warnings.FindIndex(w => string.Equals(w.Id, id, StringComparison.Ordinal));
            if (idx >= 0)
            {
                warnings[idx] = warnings[idx] with { Acknowledged = true };
                WriteList(_warningsPath, warnings);
            }
        });
    }

    public void ClearAllWarnings()
    {
        WithLock(() =>
        {
            var warnings = ReadList<SecurityWarningRecord>(_warningsPath);
            for (var i = 0; i < warnings.Count; i++)
                warnings[i] = warnings[i] with { Acknowledged = true };
            WriteList(_warningsPath, warnings);
        });
    }

    public IReadOnlyList<QuarantineFileInfo> ListQuarantinedFiles()
    {
        if (!Directory.Exists(_paths.QuarantineDir))
            return [];

        var history = GetValidationEvents();
        var list = new List<QuarantineFileInfo>();

        foreach (var file in new DirectoryInfo(_paths.QuarantineDir)
                     .GetFiles("*.quarantine")
                     .OrderByDescending(f => f.LastWriteTimeUtc))
        {
            var sha = Path.GetFileNameWithoutExtension(file.Name);
            if (!IsValidSha256Hex(sha))
                continue;

            var match = history.FirstOrDefault(h =>
                string.Equals(h.Sha256, sha, StringComparison.OrdinalIgnoreCase) &&
                h.Result == ValidationResultKind.Quarantined);

            list.Add(new QuarantineFileInfo(
                Sha256: sha.ToLowerInvariant(),
                OriginalFileName: match?.FileName ?? $"{sha[..12]}.quarantine",
                Reason: match?.Reason ?? "Quarantined by security scanner.",
                QuarantinedAtUtc: match?.ScanDateUtc ?? new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero),
                SizeBytes: file.Length,
                QuarantineFilePath: file.FullName));
        }

        return list;
    }

    public QuarantineInspectResult InspectQuarantinedFile(string sha256)
    {
        if (!IsValidSha256Hex(sha256))
            return new QuarantineInspectResult(false, "Invalid quarantine identifier.", sha256, string.Empty, string.Empty, 0, DateTimeOffset.MinValue, string.Empty, false);

        var normalized = sha256.ToLowerInvariant();
        var qPath = Path.Combine(_paths.QuarantineDir, $"{normalized}.quarantine");
        if (!File.Exists(qPath))
            return new QuarantineInspectResult(false, "Quarantined file no longer exists.", normalized, string.Empty, string.Empty, 0, DateTimeOffset.MinValue, string.Empty, false);

        var info = new FileInfo(qPath);
        var history = GetValidationEvents();
        var match = history.FirstOrDefault(h =>
            string.Equals(h.Sha256, normalized, StringComparison.OrdinalIgnoreCase) &&
            h.Result == ValidationResultKind.Quarantined);

        string actualHash;
        string headerHex;
        try
        {
            using var fs = new FileStream(qPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var header = new byte[Math.Min(48, (int)Math.Min(48, fs.Length))];
            var read = fs.Read(header, 0, header.Length);
            headerHex = string.Join(" ", header.Take(read).Select(b => b.ToString("X2")));
            fs.Position = 0;
            actualHash = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            return new QuarantineInspectResult(false, $"Unable to inspect quarantined file: {ex.Message}", normalized, match?.FileName ?? normalized, match?.Reason ?? string.Empty, info.Length, info.LastWriteTimeUtc, string.Empty, false);
        }

        return new QuarantineInspectResult(
            Ok: true,
            Message: "Quarantined artifact inspected safely (read-only).",
            Sha256: actualHash,
            OriginalFileName: match?.FileName ?? $"{normalized[..12]}.quarantine",
            Reason: match?.Reason ?? "Quarantined by security scanner.",
            SizeBytes: info.Length,
            QuarantinedAtUtc: match?.ScanDateUtc ?? new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero),
            HeaderHexPreview: string.IsNullOrEmpty(headerHex) ? "(empty)" : headerHex,
            HashVerified: string.Equals(actualHash, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public QuarantineActionResult RestoreQuarantinedFile(
        string sha256,
        LibraryStore store,
        Func<string, MalwareScanResult>? scannerOverride = null,
        bool allowUnscanned = false)
    {
        if (!IsValidSha256Hex(sha256))
            return new QuarantineActionResult(false, "Invalid quarantine identifier.");

        var normalized = sha256.ToLowerInvariant();
        var qPath = Path.Combine(_paths.QuarantineDir, $"{normalized}.quarantine");
        if (!File.Exists(qPath))
            return new QuarantineActionResult(false, "Quarantined file not found.");

        var history = GetValidationEvents();
        var match = history.FirstOrDefault(h =>
            string.Equals(h.Sha256, normalized, StringComparison.OrdinalIgnoreCase) &&
            h.Result == ValidationResultKind.Quarantined);

        var origName = match?.FileName;
        var ext = Path.GetExtension(origName ?? string.Empty).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext))
            ext = InferMediaExtensionFromHeader(qPath) ?? string.Empty;

        if (string.IsNullOrEmpty(ext))
            return new QuarantineActionResult(false, "Cannot restore: file format could not be verified as supported media.");

        var stageTemp = Path.Combine(_paths.StagingDir, $"{Guid.NewGuid():N}{ext}");
        try
        {
            _paths.EnsureDirectoriesExist();
            File.Copy(qPath, stageTemp, overwrite: true);

            var contentCheck = WallpaperValidator.ValidateFile(stageTemp, expectedExtensionOverride: ext);
            if (!contentCheck.IsValid)
                return new QuarantineActionResult(false, $"Restore blocked: {contentCheck.Reason}");

            var scan = (scannerOverride ?? LocalMalwareScanner.ScanFile)(stageTemp);
            if (scan.Outcome == AvScanOutcome.ThreatQuarantined)
            {
                RecordEvent(_paths, origName ?? $"{normalized[..12]}{ext}", ValidationResultKind.Quarantined, scan.Outcome, $"Re-scan blocked restore: {scan.Message}", normalized, new FileInfo(stageTemp).Length);
                return new QuarantineActionResult(false, $"Restore blocked: {scan.Message}");
            }

            if (scan.Outcome == AvScanOutcome.ScannerUnavailable && !allowUnscanned)
                return new QuarantineActionResult(false, $"Restore blocked: {scan.Message}");

            var id = normalized[..16];
            var baseName = Path.GetFileNameWithoutExtension(origName ?? "restored");
            var safeBase = new string(baseName.Where(c => !Path.GetInvalidFileNameChars().Contains(c) && c != '.').ToArray()).Trim();
            if (string.IsNullOrEmpty(safeBase)) safeBase = "restored";
            if (safeBase.Length > 48) safeBase = safeBase[..48];

            var storedPath = Path.Combine(_paths.LibraryDir, $"{id}_{safeBase}{ext}");
            if (!File.Exists(storedPath))
                File.Move(stageTemp, storedPath, overwrite: false);

            var (w, h) = contentCheck.IsVideo ? (0, 0) : WallpaperImporter.TryReadImageDimensions(storedPath);
            var sizeBytes = new FileInfo(storedPath).Length;
            var entry = new LibraryEntry(
                id,
                origName ?? $"{safeBase}{ext}",
                storedPath,
                normalized,
                contentCheck.IsVideo,
                scan.Outcome,
                DateTimeOffset.UtcNow,
                null,
                sizeBytes,
                w,
                h,
                contentCheck.Kind);

            store.AddOrUpdate(entry);
            try { File.Delete(qPath); } catch { }

            RecordEvent(_paths, entry.DisplayName, ValidationResultKind.Clean, scan.Outcome, "Restored from quarantine after validation.", normalized, sizeBytes);
            return new QuarantineActionResult(true, $"Restored \"{entry.DisplayName}\" to library.", entry);
        }
        finally
        {
            try
            {
                if (File.Exists(stageTemp))
                    File.Delete(stageTemp);
            }
            catch
            {
            }
        }
    }

    public QuarantineActionResult DeleteQuarantinedFile(string sha256)
    {
        if (!IsValidSha256Hex(sha256))
            return new QuarantineActionResult(false, "Invalid quarantine identifier.");

        var normalized = sha256.ToLowerInvariant();
        var qPath = Path.Combine(_paths.QuarantineDir, $"{normalized}.quarantine");
        if (!File.Exists(qPath))
            return new QuarantineActionResult(false, "Quarantined file not found.");

        try
        {
            File.Delete(qPath);
            return new QuarantineActionResult(true, "Quarantined file permanently deleted.");
        }
        catch (Exception ex)
        {
            return new QuarantineActionResult(false, $"Failed to delete quarantined file: {ex.Message}");
        }
    }

    public static bool IsValidSha256Hex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length != 64)
            return false;

        foreach (var c in value)
        {
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                return false;
        }
        return true;
    }

    private static string? InferMediaExtensionFromHeader(string filePath)
    {
        try
        {
            Span<byte> h = stackalloc byte[16];
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var read = fs.Read(h);
            if (read >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return ".png";
            if (read >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
            if (read >= 2 && h[0] == 0x42 && h[1] == 0x4D) return ".bmp";
            if (read >= 6 && h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46) return ".gif";
            if (read >= 12 && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&
                h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50) return ".webp";
            if (read >= 8 && h[4] == 0x66 && h[5] == 0x74 && h[6] == 0x79 && h[7] == 0x70) return ".mp4";
        }
        catch
        {
        }
        return null;
    }

    private void AddWarningInternal(string severity, string title, string message)
    {
        var warnings = ReadList<SecurityWarningRecord>(_warningsPath);
        var existingIdx = warnings.FindIndex(w =>
            !w.Acknowledged &&
            string.Equals(w.Title, title, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(w.Message, message, StringComparison.OrdinalIgnoreCase));

        if (existingIdx >= 0)
        {
            warnings[existingIdx] = warnings[existingIdx] with { CreatedAtUtc = DateTimeOffset.UtcNow, Severity = severity };
        }
        else
        {
            warnings.Insert(0, new SecurityWarningRecord(
                Id: Guid.NewGuid().ToString("N")[..12],
                CreatedAtUtc: DateTimeOffset.UtcNow,
                Severity: severity,
                Title: title,
                Message: message,
                Acknowledged: false));
        }

        if (warnings.Count > MaxWarningRecords)
            warnings.RemoveRange(MaxWarningRecords, warnings.Count - MaxWarningRecords);
        WriteList(_warningsPath, warnings);
    }

    private void WithLock(Action action)
    {
        var acquired = false;
        try { acquired = _mutex.WaitOne(TimeSpan.FromSeconds(3)); }
        catch (AbandonedMutexException) { acquired = true; }

        if (!acquired)
            return;

        try { action(); }
        finally { try { _mutex.ReleaseMutex(); } catch { } }
    }

    private static List<T> ReadList<T>(string path)
    {
        try
        {
            if (!File.Exists(path))
                return [];
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            return JsonSerializer.Deserialize<List<T>>(sr.ReadToEnd()) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static void WriteList<T>(string path, List<T> items)
    {
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(items, JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _mutex.Dispose();
    }
}
