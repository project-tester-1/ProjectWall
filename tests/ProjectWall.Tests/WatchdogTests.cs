using ProjectWall.Core.Watchdog;
using Xunit;

namespace ProjectWall.Tests;

public class WatchdogTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"pw_wd_{Guid.NewGuid():N}");

    public WatchdogTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void TriggersPauseOnlyAfterSustainedLoadAndResumesAfterCooldown()
    {
        var evaluator = new WatchdogEvaluator();
        var t0 = DateTimeOffset.UtcNow;

        Assert.Equal(WatchdogAction.None, evaluator.Evaluate(85, 10, 100, t0));
        Assert.Equal(WatchdogAction.None, evaluator.Evaluate(85, 10, 100, t0.AddSeconds(10)));
        Assert.Equal(WatchdogAction.PauseForLoad, evaluator.Evaluate(85, 10, 100, t0.AddSeconds(15)));
        Assert.True(evaluator.IsLoadPaused);

        // Cooldown of 30s must elapse before resuming even when load drops.
        Assert.Equal(WatchdogAction.None, evaluator.Evaluate(20, 10, 100, t0.AddSeconds(30)));
        Assert.Equal(WatchdogAction.ResumeFromLoad, evaluator.Evaluate(20, 10, 100, t0.AddSeconds(45)));
        Assert.False(evaluator.IsLoadPaused);
    }

    [Fact]
    public void TriggersSoftTrimAndHardStopOnRamThresholds()
    {
        var evaluator = new WatchdogEvaluator();
        var t0 = DateTimeOffset.UtcNow;

        Assert.Equal(WatchdogAction.SoftMemoryTrim, evaluator.Evaluate(10, 10, 410, t0));
        Assert.Equal(WatchdogAction.SoftMemoryTrim, evaluator.Evaluate(10, 10, 505, t0));
        Assert.Equal(WatchdogAction.SoftMemoryTrim, evaluator.Evaluate(10, 10, 505, t0.AddSeconds(2.5)));
        Assert.Equal(WatchdogAction.StopToStaticFallback, evaluator.Evaluate(10, 10, 505, t0.AddSeconds(5)));
        Assert.Equal(WatchdogAction.None, evaluator.Evaluate(10, 10, 505, t0.AddSeconds(7.5)));
    }

    [Fact]
    public void CrashLoopGuardActivatesSafeModeAfterTwoUncleanStartsIn15Seconds()
    {
        var guard = new CrashLoopGuard(_tempDir);
        var t0 = DateTimeOffset.UtcNow;

        Assert.False(guard.RecordStartupAndCheckSafeMode(t0));
        Assert.False(guard.RecordStartupAndCheckSafeMode(t0.AddSeconds(5)));
        Assert.True(guard.RecordStartupAndCheckSafeMode(t0.AddSeconds(10)));

        guard.MarkCleanExit();
        Assert.False(guard.RecordStartupAndCheckSafeMode(t0.AddSeconds(12)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
