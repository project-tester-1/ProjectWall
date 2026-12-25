namespace ProjectWall.Core.Storage;

public sealed class AppPaths
{
    public string DataRoot { get; }
    public bool IsPortable { get; }

    public string ConfigDir => Path.Combine(DataRoot, "config");
    public string LibraryDir => Path.Combine(DataRoot, "library");
    public string ThumbnailsDir => Path.Combine(DataRoot, "thumbnails");
    public string FallbackDir => Path.Combine(DataRoot, "fallback");
    public string QuarantineDir => Path.Combine(DataRoot, "quarantine");
    public string StagingDir => Path.Combine(DataRoot, "staging");
    public string WebWallpapersDir => Path.Combine(DataRoot, "web_wallpapers");
    public string WebView2ProfileDir => Path.Combine(DataRoot, "webview2_profile");
    public string LogsDir => Path.Combine(DataRoot, "logs");

    public AppPaths(string? baseDirOverride = null, string? localAppDataOverride = null)
    {
        var baseDir = baseDirOverride ?? AppContext.BaseDirectory;
        var portableFlag = Path.Combine(baseDir, "portable.flag");
        var portableData = Path.Combine(baseDir, "data");

        if (File.Exists(portableFlag) || Directory.Exists(portableData))
        {
            IsPortable = true;
            DataRoot = portableData;
        }
        else
        {
            IsPortable = false;
            var localAppData = localAppDataOverride
                ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            DataRoot = Path.Combine(localAppData, AppDefaults.TemporaryName);
        }
    }

    public void EnsureDirectoriesExist()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(ConfigDir);
        Directory.CreateDirectory(LibraryDir);
        Directory.CreateDirectory(ThumbnailsDir);
        Directory.CreateDirectory(FallbackDir);
        Directory.CreateDirectory(QuarantineDir);
        Directory.CreateDirectory(StagingDir);
        Directory.CreateDirectory(WebWallpapersDir);
        Directory.CreateDirectory(LogsDir);
    }
}
