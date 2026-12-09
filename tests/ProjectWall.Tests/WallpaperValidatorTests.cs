using ProjectWall.Core.Security;
using Xunit;

namespace ProjectWall.Tests;

public class WallpaperValidatorTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_test_{Guid.NewGuid():N}");

    public WallpaperValidatorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void RejectsBlockedExecutableExtension()
    {
        var path = Path.Combine(_tempDir, "payload.exe");
        File.WriteAllBytes(path, [0x4D, 0x5A, 0x90, 0x00]);

        var result = WallpaperValidator.ValidateFile(path);

        Assert.False(result.IsValid);
        Assert.Equal(ValidationStatus.BlockedExtension, result.Status);
    }

    [Fact]
    public void RejectsPolyglotExecutableWithMp4Extension()
    {
        var path = Path.Combine(_tempDir, "fake.mp4");
        File.WriteAllBytes(path, [0x4D, 0x5A, 0x90, 0x00, 0x66, 0x74, 0x79, 0x70]);

        var result = WallpaperValidator.ValidateFile(path);

        Assert.False(result.IsValid);
        Assert.Equal(ValidationStatus.SignatureMismatch, result.Status);
    }

    [Fact]
    public void RejectsAlternateDataStreamPath()
    {
        var path = Path.Combine(_tempDir, "image.png:hidden");

        var result = WallpaperValidator.ValidateFile(path);

        Assert.False(result.IsValid);
        Assert.Equal(ValidationStatus.InvalidPath, result.Status);
    }

    [Fact]
    public void AcceptsValidPngHeader()
    {
        var path = Path.Combine(_tempDir, "valid.png");
        File.WriteAllBytes(path, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00]);

        var result = WallpaperValidator.ValidateFile(path);

        Assert.True(result.IsValid);
        Assert.False(result.IsVideo);
    }

    [Fact]
    public void AcceptsValidMp4Header()
    {
        var path = Path.Combine(_tempDir, "valid.mp4");
        File.WriteAllBytes(path, [0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70, 0x6D, 0x70, 0x34, 0x32]);

        var result = WallpaperValidator.ValidateFile(path);

        Assert.True(result.IsValid);
        Assert.True(result.IsVideo);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
