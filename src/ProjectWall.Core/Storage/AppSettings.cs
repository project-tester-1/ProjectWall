using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProjectWall.Core.Media;

namespace ProjectWall.Core.Storage;

public enum MultiMonitorMode
{
    PrimaryOnly,
    Clone,
    Span
}

public enum WallpaperFitMode
{
    Fill,
    Fit,
    Stretch,
    Center
}

public sealed class AppSettings
{
    public int FpsCap { get; set; } = AppDefaults.FpsCap;
    public int WatchdogRamLimitMb { get; set; } = AppDefaults.WatchdogRamLimitMb;
    public double CpuPausePercent { get; set; } = AppDefaults.CpuPauseThresholdPercent;
    public double CpuResumePercent { get; set; } = AppDefaults.CpuResumeThresholdPercent;
    public double GpuPausePercent { get; set; } = AppDefaults.GpuPauseThresholdPercent;
    public double GpuResumePercent { get; set; } = AppDefaults.GpuResumeThresholdPercent;
    public bool PauseOnBattery { get; set; } = AppDefaults.PauseOnBattery;
    public bool StartWithWindows { get; set; } = AppDefaults.StartWithWindows;
    public bool DesktopPhysicsEnabled { get; set; } = false;
    public MultiMonitorMode MonitorMode { get; set; } = MultiMonitorMode.PrimaryOnly;
    public WallpaperFitMode FitMode { get; set; } = WallpaperFitMode.Fill;
    public string? ActiveWallpaperPath { get; set; }
    public WallpaperKind ActiveWallpaperKind { get; set; } = WallpaperKind.Web;
    public string? ActiveInteractivePresetId { get; set; }
    public string? ActiveDynamicSceneId { get; set; }
    public string? ActiveWebWallpaperId { get; set; } = "preset_project_wall";
    public double InteractiveSpeed { get; set; } = 1.0;
    public double InteractiveIntensity { get; set; } = 1.0;
    public string InteractiveAccentHex { get; set; } = "#2563EB";
    public bool InteractiveCursorReactive { get; set; } = true;
    public GameDifficulty InteractiveDifficulty { get; set; } = GameDifficulty.Normal;
    public int InteractiveStyleIndex { get; set; } = 0;
    public int ActiveMonitorIndex { get; set; } = -1;
    public DateTimeOffset? LastModifiedUtc { get; set; }
    public Dictionary<int, string> PerMonitorStaticWallpapers { get; set; } = [];
    public List<string> WatchedFolders { get; set; } = [];
    public bool PlaylistEnabled { get; set; }
    public int PlaylistIntervalMinutes { get; set; } = 15;
    public bool PlaylistShuffle { get; set; }
    public bool HasAskedClosePreference { get; set; }
    public bool CloseToTrayOnExit { get; set; } = true;
    public bool AllowUnscannedImports { get; set; } = false;
    public bool ShowDesktopIcons { get; set; } = true;
    public bool TurboMode { get; set; } = false;

    public static AppSettings Load(AppPaths paths)
    {
        var file = Path.Combine(paths.ConfigDir, "settings.json");
        try
        {
            if (!File.Exists(file))
                return new AppSettings();

            var json = File.ReadAllText(file);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppPaths paths)
    {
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
