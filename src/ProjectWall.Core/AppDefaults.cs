namespace ProjectWall.Core;

/// <summary>
/// Handpicked Stage 0 defaults and visual design tokens.
/// </summary>
public static class AppDefaults
{
    public const string TemporaryName = "ProjectWall";

    // Performance & Watchdog Defaults
    public const int FpsCap = 30;
    public const int WatchdogRamLimitMb = 300;
    public const int WatchdogSoftWarningMb = 240;
    public const int CpuPauseThresholdPercent = 80;
    public const int CpuResumeThresholdPercent = 65;
    public const int GpuPauseThresholdPercent = 85;
    public const int GpuResumeThresholdPercent = 70;
    public const int SustainedLoadTriggerSeconds = 15;
    public const int AutoPauseCooldownSeconds = 30;
    public const bool PauseOnBattery = false;
    public const bool StartWithWindows = true;

    // Matte Charcoal Visual Palette
    public const string ColorBackground = "#131318";
    public const string ColorSurface = "#292934";
    public const string ColorAccent = "#8989AA";
    public const string ColorPrimaryText = "#E6E6EB";
    public const string ColorSecondaryText = "#A2A2AD";
    public const string ColorBorder = "#363641";
    public const string ColorHover = "#333341";
    public const int CornerRadiusPx = 6;
    public const string PrimaryFontFamily = "Inter";
}
