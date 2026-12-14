using System.Buffers.Binary;
using ProjectWall.Core.Media;

namespace ProjectWall.Core.Security;

public enum ValidationStatus
{
    Valid,
    InvalidPath,
    BlockedExtension,
    UnsupportedFormat,
    SignatureMismatch,
    FileTooLarge,
    IoError
}

public sealed record ValidationResult(
    ValidationStatus Status,
    string Reason,
    bool IsVideo = false,
    WallpaperKind Kind = WallpaperKind.Static)
{
    public bool IsValid => Status == ValidationStatus.Valid;
}

public static class WallpaperValidator
{
    public const long DefaultMaxFileSizeBytes = 512L * 1024 * 1024;

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif"
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mov", ".wmv"
    };

    private static readonly HashSet<string> DangerousExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".scr", ".bat", ".cmd", ".ps1", ".vbs", ".vbe",
        ".js", ".jse", ".wsf", ".wsh", ".hta", ".lnk", ".msi", ".msp",
        ".reg", ".com", ".pif", ".cpl", ".svg", ".html", ".htm"
    };

    public static ValidationResult ValidateSourcePath(string rawPath, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
    {
        if (string.IsNullOrWhiteSpace(rawPath) || rawPath.IndexOf('\0') >= 0)
            return new ValidationResult(ValidationStatus.InvalidPath, "Path is empty or contains invalid characters.");

        // Reject NTFS Alternate Data Streams (colon anywhere after drive letter).
        var colonIndex = rawPath.IndexOf(':', 2);
        if (colonIndex >= 0)
            return new ValidationResult(ValidationStatus.InvalidPath, "Alternate data streams are not permitted.");

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(rawPath);
        }
        catch (Exception)
        {
            return new ValidationResult(ValidationStatus.InvalidPath, "Path could not be canonicalized.");
        }

        if (fullPath.StartsWith(@"\\", StringComparison.Ordinal))
            return new ValidationResult(ValidationStatus.InvalidPath, "Network UNC paths are not permitted.");

        if (!File.Exists(fullPath))
            return new ValidationResult(ValidationStatus.InvalidPath, "File does not exist.");

        if (HasReparsePointInHierarchy(fullPath))
            return new ValidationResult(ValidationStatus.InvalidPath, "Symbolic links, junctions, and reparse points are not permitted.");

        try
        {
            var info = new FileInfo(fullPath);
            if (info.Length <= 0)
                return new ValidationResult(ValidationStatus.UnsupportedFormat, "File is empty.");

            if (info.Length > maxFileSizeBytes)
                return new ValidationResult(ValidationStatus.FileTooLarge, $"File exceeds {maxFileSizeBytes / (1024 * 1024)} MB limit.");
        }
        catch (Exception)
        {
            return new ValidationResult(ValidationStatus.IoError, "Unable to inspect file metadata.");
        }

        var ext = Path.GetExtension(fullPath);
        if (string.IsNullOrEmpty(ext) || DangerousExtensions.Contains(ext))
            return new ValidationResult(ValidationStatus.BlockedExtension, $"Extension '{ext}' is blocked.");

        if (!ImageExtensions.Contains(ext) && !VideoExtensions.Contains(ext))
            return new ValidationResult(ValidationStatus.UnsupportedFormat, $"Extension '{ext}' is not supported.");

        return new ValidationResult(ValidationStatus.Valid, "Path validated.", VideoExtensions.Contains(ext), VideoExtensions.Contains(ext) ? WallpaperKind.Video : WallpaperKind.Static);
    }

    public static ValidationResult ValidateFile(
        string rawPath,
        long maxFileSizeBytes = DefaultMaxFileSizeBytes,
        string? expectedExtensionOverride = null)
    {
        var pathResult = ValidateSourcePathForContent(rawPath, maxFileSizeBytes, expectedExtensionOverride);
        if (!pathResult.IsValid)
            return pathResult;

        var fullPath = Path.GetFullPath(rawPath);
        var ext = expectedExtensionOverride ?? Path.GetExtension(fullPath);
        var isVideo = VideoExtensions.Contains(ext);

        Span<byte> header = stackalloc byte[16];
        int bytesRead;
        try
        {
            using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            bytesRead = fs.Read(header);
        }
        catch (Exception)
        {
            return new ValidationResult(ValidationStatus.IoError, "Unable to read file header.");
        }

        if (bytesRead < 4)
            return new ValidationResult(ValidationStatus.SignatureMismatch, "File header is too short.");

        // Reject PE executables masquerading with media extensions.
        if (header[0] == 0x4D && header[1] == 0x5A)
            return new ValidationResult(ValidationStatus.SignatureMismatch, "Executable header detected.");

        var matches = ext.ToLowerInvariant() switch
        {
            ".png" => bytesRead >= 8 &&
                      header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                      header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".bmp" => header[0] == 0x42 && header[1] == 0x4D,
            ".webp" => bytesRead >= 12 &&
                       header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                       header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            ".gif" => bytesRead >= 6 &&
                      header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38 &&
                      (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61,
            ".mp4" or ".m4v" or ".mov" => IsIsoBmff(header[..bytesRead]),
            ".wmv" => bytesRead >= 16 &&
                      BinaryPrimitives.ReadUInt32LittleEndian(header) == 0x75B22630,
            _ => false
        };

        if (!matches)
            return new ValidationResult(ValidationStatus.SignatureMismatch, $"File signature does not match '{ext}'.");

        var kind = isVideo
            ? WallpaperKind.Video
            : DetectAnimatedImage(fullPath, ext)
                ? WallpaperKind.AnimatedImage
                : WallpaperKind.Static;

        return new ValidationResult(ValidationStatus.Valid, "Validated.", isVideo, kind);
    }

    public static WallpaperKind DetectWallpaperKind(string filePath, string? expectedExtensionOverride = null)
    {
        var ext = (expectedExtensionOverride ?? Path.GetExtension(filePath)).ToLowerInvariant();
        if (VideoExtensions.Contains(ext))
            return WallpaperKind.Video;

        if (ext is ".gif" or ".webp" && File.Exists(filePath) && DetectAnimatedImage(filePath, ext))
            return WallpaperKind.AnimatedImage;

        return WallpaperKind.Static;
    }

    private static bool DetectAnimatedImage(string fullPath, string ext)
    {
        try
        {
            if (ext.Equals(".gif", StringComparison.OrdinalIgnoreCase))
                return HasMultipleGifFrames(fullPath);

            if (ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
                return IsAnimatedWebp(fullPath);
        }
        catch
        {
        }

        return false;
    }

    private static bool IsAnimatedWebp(string fullPath)
    {
        Span<byte> buf = stackalloc byte[32];
        using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var read = fs.Read(buf);
        if (read < 21)
            return false;

        // VP8X extended WebP header stores the animation flag in bit 1 (0x02) of byte 20.
        if (buf[12] == (byte)'V' && buf[13] == (byte)'P' && buf[14] == (byte)'8' && buf[15] == (byte)'X')
            return (buf[20] & 0x02) != 0;

        return false;
    }

    private static bool HasMultipleGifFrames(string fullPath)
    {
        using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> header = stackalloc byte[13];
        if (fs.Read(header) < 13)
            return false;

        if ((header[10] & 0x80) != 0)
        {
            var gctSize = 3 * (1 << ((header[10] & 0x07) + 1));
            fs.Seek(gctSize, SeekOrigin.Current);
        }

        Span<byte> imgDesc = stackalloc byte[9];
        var frameCount = 0;
        while (fs.Position < fs.Length)
        {
            var marker = fs.ReadByte();
            if (marker < 0 || marker == 0x3B)
                break;

            if (marker == 0x2C)
            {
                frameCount++;
                if (frameCount > 1)
                    return true;

                if (fs.Read(imgDesc) < 9)
                    break;

                if ((imgDesc[8] & 0x80) != 0)
                {
                    var lctSize = 3 * (1 << ((imgDesc[8] & 0x07) + 1));
                    fs.Seek(lctSize, SeekOrigin.Current);
                }

                // Skip LZW minimum code size byte, then sub-blocks.
                if (fs.ReadByte() < 0)
                    break;

                SkipGifSubBlocks(fs);
            }
            else if (marker == 0x21)
            {
                if (fs.ReadByte() < 0)
                    break;

                SkipGifSubBlocks(fs);
            }
            else
            {
                break;
            }
        }

        return false;
    }

    private static void SkipGifSubBlocks(Stream fs)
    {
        while (true)
        {
            var len = fs.ReadByte();
            if (len <= 0)
                break;
            fs.Seek(len, SeekOrigin.Current);
        }
    }

    private static ValidationResult ValidateSourcePathForContent(
        string rawPath,
        long maxFileSizeBytes,
        string? expectedExtensionOverride)
    {
        if (expectedExtensionOverride is null)
            return ValidateSourcePath(rawPath, maxFileSizeBytes);

        if (string.IsNullOrWhiteSpace(rawPath) || rawPath.IndexOf('\0') >= 0)
            return new ValidationResult(ValidationStatus.InvalidPath, "Path is empty or contains invalid characters.");

        var fullPath = Path.GetFullPath(rawPath);
        if (!File.Exists(fullPath))
            return new ValidationResult(ValidationStatus.InvalidPath, "File does not exist.");

        if (HasReparsePointInHierarchy(fullPath))
            return new ValidationResult(ValidationStatus.InvalidPath, "Symbolic links, junctions, and reparse points are not permitted.");

        var info = new FileInfo(fullPath);
        if (info.Length <= 0)
            return new ValidationResult(ValidationStatus.UnsupportedFormat, "File is empty.");
        if (info.Length > maxFileSizeBytes)
            return new ValidationResult(ValidationStatus.FileTooLarge, $"File exceeds {maxFileSizeBytes / (1024 * 1024)} MB limit.");

        if (string.IsNullOrEmpty(expectedExtensionOverride) || DangerousExtensions.Contains(expectedExtensionOverride))
            return new ValidationResult(ValidationStatus.BlockedExtension, $"Extension '{expectedExtensionOverride}' is blocked.");

        var isImage = ImageExtensions.Contains(expectedExtensionOverride);
        var isVideo = VideoExtensions.Contains(expectedExtensionOverride);
        if (!isImage && !isVideo)
            return new ValidationResult(ValidationStatus.UnsupportedFormat, $"Extension '{expectedExtensionOverride}' is not supported.");

        return new ValidationResult(ValidationStatus.Valid, "Path validated.", isVideo);
    }

    public static bool HasReparsePointInHierarchy(string fullPath)
    {
        try
        {
            var leafAttrs = File.GetAttributes(fullPath);
            if ((leafAttrs & FileAttributes.ReparsePoint) != 0)
                return true;

            var root = Path.GetPathRoot(fullPath);
            var dir = Path.GetDirectoryName(fullPath);
            while (!string.IsNullOrEmpty(dir) && !string.Equals(dir, root, StringComparison.OrdinalIgnoreCase))
            {
                var dirAttrs = File.GetAttributes(dir);
                if ((dirAttrs & FileAttributes.ReparsePoint) != 0)
                    return true;

                dir = Path.GetDirectoryName(dir);
            }
        }
        catch
        {
            return true;
        }

        return false;
    }

    private static bool IsIsoBmff(ReadOnlySpan<byte> header)
    {
        if (header.Length < 8)
            return false;

        // ISO Base Media File Format places 'ftyp' at bytes 4..7.
        return header[4] == 0x66 && header[5] == 0x74 && header[6] == 0x79 && header[7] == 0x70;
    }
}
