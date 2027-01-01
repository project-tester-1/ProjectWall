using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Media;

namespace ProjectWall.Core.Storage;

public enum MultiMonitorMode
{
    PrimaryOnly,
    Clone,
    Span,
    PerDisplay
}

public enum WallpaperFitMode
{
    Fill,
    Fit,
    Stretch,
    Center,
    Span
}

public sealed class MonitorSlotConfig
{
    public WallpaperKind Kind { get; set; } = WallpaperKind.Static;
    public string? TargetIdOrPath { get; set; }
    public WallpaperFitMode FitMode { get; set; } = WallpaperFitMode.Fill;
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    public bool SlideshowEnabled { get; set; }
    public int SlideshowIntervalMinutes { get; set; } = 15;
    public bool SlideshowShuffle { get; set; }
    public string? SlideshowFilter { get; set; }
}

public sealed class WatchedFolderConfig
{
    public string Path { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IncludeSubfolders { get; set; }
    public bool AutoScan { get; set; } = true;
    public DateTimeOffset? LastScanUtc { get; set; }
    public string? LastError { get; set; }
    public int FilesFound { get; set; }
    public int ImportedCount { get; set; }
    public int PendingCount { get; set; }
}

public sealed class WallpaperItemMetadata
{
    public bool IsFavorite { get; set; }
    public List<string> Tags { get; set; } = [];
    public List<string> Collections { get; set; } = [];
}

public sealed class AppSettings
{
    public int FpsCap { get; set; } = AppDefaults.FpsCap;
    public int WatchdogRamLimitMb { get; set; } = AppDefaults.WatchdogRamLimitMb;
    public double CpuPausePercent { get; set; } = AppDefaults.CpuPauseThresholdPercent;
    public double CpuResumePercent { get; set; } = AppDefaults.CpuResumeThresholdPercent;
    public double GpuPausePercent { get; set; } = AppDefaults.GpuPauseThresholdPercent;
    public double GpuResumePercent { get; set; } = AppDefaults.GpuResumeThresholdPercent;
    public bool PauseOnBattery { get; set; } = true;
    public bool AutoResumeFromBattery { get; set; } = true;
    public bool StartWithWindows { get; set; } = AppDefaults.StartWithWindows;
    public bool DesktopPhysicsEnabled { get; set; } = false;
    public MultiMonitorMode MonitorMode { get; set; } = MultiMonitorMode.PerDisplay;
    public WallpaperFitMode FitMode { get; set; } = WallpaperFitMode.Fill;
    public double WallpaperOffsetX { get; set; }
    public double WallpaperOffsetY { get; set; }
    public string? ActiveWallpaperPath { get; set; }
    public WallpaperKind ActiveWallpaperKind { get; set; } = WallpaperKind.Web;
    public string? ActiveInteractivePresetId { get; set; }
    public string? ActiveDynamicSceneId { get; set; }
    public string? ActiveWebWallpaperId { get; set; } = "preset_project_wall";
    public string? LastSavedStaticWallpaperPath { get; set; }
    public string? OriginalWindowsWallpaperPath { get; set; }
    public double InteractiveSpeed { get; set; } = 1.0;
    public double InteractiveIntensity { get; set; } = 1.0;
    public string InteractiveAccentHex { get; set; } = "#2563EB";
    public bool InteractiveCursorReactive { get; set; } = true;
    public GameDifficulty InteractiveDifficulty { get; set; } = GameDifficulty.Normal;
    public int InteractiveStyleIndex { get; set; } = 0;
    public int ActiveMonitorIndex { get; set; } = -1;
    public DateTimeOffset? LastModifiedUtc { get; set; }
    public Dictionary<int, string> PerMonitorStaticWallpapers { get; set; } = [];
    public Dictionary<int, MonitorSlotConfig> MonitorSlots { get; set; } = [];
    public Dictionary<string, WallpaperItemMetadata> ItemMetadata { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CustomCollections { get; set; } = [];
    public List<string> WatchedFolders { get; set; } = [];
    public List<WatchedFolderConfig> WatchedFolderConfigs { get; set; } = [];
    public bool PlaylistEnabled { get; set; }
    public int PlaylistIntervalMinutes { get; set; } = 15;
    public bool PlaylistShuffle { get; set; }
    public bool HasAskedClosePreference { get; set; }
    public bool CloseToTrayOnExit { get; set; } = true;
    public bool AllowUnscannedImports { get; set; } = false;
    public bool ShowDesktopIcons { get; set; } = true;
    public bool TurboMode { get; set; } = false;

    public static string GetDefaultFolderDisplayName(string folderPath)
    {
        var trimmed = (folderPath ?? string.Empty).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? trimmed : name;
    }

    public void SyncWatchedFolders()
    {
        WatchedFolders ??= [];
        WatchedFolderConfigs ??= [];

        WatchedFolderConfigs.RemoveAll(c => string.IsNullOrWhiteSpace(c.Path));

        foreach (var path in WatchedFolders.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!WatchedFolderConfigs.Any(c => string.Equals(c.Path, path, StringComparison.OrdinalIgnoreCase)))
            {
                WatchedFolderConfigs.Add(new WatchedFolderConfig
                {
                    Path = path,
                    DisplayName = GetDefaultFolderDisplayName(path),
                    IncludeSubfolders = false,
                    AutoScan = true
                });
            }
        }

        foreach (var cfg in WatchedFolderConfigs)
        {
            if (string.IsNullOrWhiteSpace(cfg.DisplayName))
                cfg.DisplayName = GetDefaultFolderDisplayName(cfg.Path);

            if (!WatchedFolders.Any(p => string.Equals(p, cfg.Path, StringComparison.OrdinalIgnoreCase)))
                WatchedFolders.Add(cfg.Path);
        }
    }

    public static AppSettings Load(AppPaths paths)
    {
        var file = Path.Combine(paths.ConfigDir, "settings.json");
        try
        {
            if (!File.Exists(file))
                return new AppSettings();

            var json = File.ReadAllText(file);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            loaded.ItemMetadata = new Dictionary<string, WallpaperItemMetadata>(loaded.ItemMetadata ?? [], StringComparer.OrdinalIgnoreCase);
            loaded.MonitorSlots ??= [];
            loaded.CustomCollections ??= [];
            loaded.PerMonitorStaticWallpapers ??= [];
            loaded.WatchedFolders ??= [];
            loaded.WatchedFolderConfigs ??= [];
            loaded.SyncWatchedFolders();
            return loaded;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppPaths paths)
    {
        SyncWatchedFolders();
        paths.EnsureDirectoriesExist();
        var file = Path.Combine(paths.ConfigDir, "settings.json");
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(file).ToLowerInvariant())))[..16];
        using var mutex = new Mutex(false, $@"Local\ProjectWall.AppSettings.{keyHash}");
        var acquired = false;
        try
        {
            acquired = mutex.WaitOne(TimeSpan.FromSeconds(5));
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        if (!acquired)
            throw new TimeoutException("Timed out waiting for AppSettings cross-process mutex.");

        try
        {
            var tmp = $"{file}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, file, overwrite: true);
        }
        finally
        {
            try { mutex.ReleaseMutex(); } catch { }
        }
    }
}
