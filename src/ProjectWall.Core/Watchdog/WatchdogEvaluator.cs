namespace ProjectWall.Core.Watchdog;

public enum WatchdogAction
{
    None,
    SoftMemoryTrim,
    PauseForLoad,
    ResumeFromLoad,
    StopToStaticFallback
}

public sealed class WatchdogPolicy
{
    public int RamSoftWarningMb { get; init; } = AppDefaults.WatchdogSoftWarningMb;
    public int RamHardLimitMb { get; init; } = AppDefaults.WatchdogRamLimitMb;
    public double CpuPausePercent { get; init; } = AppDefaults.CpuPauseThresholdPercent;
    public double CpuResumePercent { get; init; } = AppDefaults.CpuResumeThresholdPercent;
    public double GpuPausePercent { get; init; } = AppDefaults.GpuPauseThresholdPercent;
    public double GpuResumePercent { get; init; } = AppDefaults.GpuResumeThresholdPercent;
    public TimeSpan SustainedTriggerDuration { get; init; } = TimeSpan.FromSeconds(AppDefaults.SustainedLoadTriggerSeconds);
    public TimeSpan CooldownDuration { get; init; } = TimeSpan.FromSeconds(AppDefaults.AutoPauseCooldownSeconds);
}

public sealed class WatchdogEvaluator
{
    private readonly WatchdogPolicy _policy;
    private DateTimeOffset? _highLoadStart;
    private DateTimeOffset? _pausedAt;

    public bool IsLoadPaused { get; private set; }

    public WatchdogEvaluator(WatchdogPolicy? policy = null)
    {
        _policy = policy ?? new WatchdogPolicy();
    }

    public WatchdogAction Evaluate(double cpuPercent, double gpuPercent, double ramMb, DateTimeOffset now)
    {
        if (ramMb >= _policy.RamHardLimitMb)
        {
            _highLoadStart = null;
            return WatchdogAction.StopToStaticFallback;
        }

        var isOverThreshold = cpuPercent >= _policy.CpuPausePercent || gpuPercent >= _policy.GpuPausePercent;
        var isBelowResume = cpuPercent < _policy.CpuResumePercent && gpuPercent < _policy.GpuResumePercent;

        if (!IsLoadPaused)
        {
            if (isOverThreshold)
            {
                _highLoadStart ??= now;
                if (now - _highLoadStart.Value >= _policy.SustainedTriggerDuration)
                {
                    IsLoadPaused = true;
                    _pausedAt = now;
                    _highLoadStart = null;
                    return WatchdogAction.PauseForLoad;
                }
            }
            else
            {
                _highLoadStart = null;
            }

            if (ramMb >= _policy.RamSoftWarningMb)
                return WatchdogAction.SoftMemoryTrim;

            return WatchdogAction.None;
        }

        if (_pausedAt.HasValue &&
            now - _pausedAt.Value >= _policy.CooldownDuration &&
            isBelowResume)
        {
            IsLoadPaused = false;
            _pausedAt = null;
            return WatchdogAction.ResumeFromLoad;
        }

        return WatchdogAction.None;
    }
}
