using ProjectWall.Core.Storage;
using Xunit;

namespace ProjectWall.Tests;

public class AppPathsTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_paths_{Guid.NewGuid():N}");

    public AppPathsTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void UsesPortableDataWhenPortableFlagExists()
    {
        var baseDir = Path.Combine(_tempDir, "app");
        var localAppData = Path.Combine(_tempDir, "local");
        Directory.CreateDirectory(baseDir);
        File.WriteAllText(Path.Combine(baseDir, "portable.flag"), string.Empty);

        var paths = new AppPaths(baseDir, localAppData);

        Assert.True(paths.IsPortable);
        Assert.Equal(Path.Combine(baseDir, "data"), paths.DataRoot);
    }

    [Fact]
    public void UsesLocalAppDataByDefault()
    {
        var baseDir = Path.Combine(_tempDir, "app2");
        var localAppData = Path.Combine(_tempDir, "local2");
        Directory.CreateDirectory(baseDir);

        var paths = new AppPaths(baseDir, localAppData);

        Assert.False(paths.IsPortable);
        Assert.Equal(Path.Combine(localAppData, "ProjectWall"), paths.DataRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
