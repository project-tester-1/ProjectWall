using ProjectWall.Core;
using Xunit;

namespace ProjectWall.Tests;

public class DefaultsTests
{
    [Fact]
    public void Stage0DefaultsMatchSpecification()
    {
        Assert.Equal(30, AppDefaults.FpsCap);
        Assert.Equal(300, AppDefaults.WatchdogRamLimitMb);
        Assert.Equal(80, AppDefaults.CpuPauseThresholdPercent);
        Assert.Equal(65, AppDefaults.CpuResumeThresholdPercent);
        Assert.Equal(85, AppDefaults.GpuPauseThresholdPercent);
        Assert.Equal(70, AppDefaults.GpuResumeThresholdPercent);
        Assert.False(AppDefaults.PauseOnBattery);
        Assert.True(AppDefaults.StartWithWindows);
        Assert.Equal("#131318", AppDefaults.ColorBackground);
    }
}
