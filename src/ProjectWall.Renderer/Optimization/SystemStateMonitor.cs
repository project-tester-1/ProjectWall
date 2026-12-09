using System.Runtime.InteropServices;
using Microsoft.Win32;
using ProjectWall.Core;

namespace ProjectWall.Renderer.Optimization;

internal sealed partial class SystemStateMonitor : IDisposable
{
    private bool _pauseOnBattery;
    private bool _disposed;

    public bool IsSessionLocked { get; private set; }
    public bool IsPowerRestricted { get; private set; }

    public event Action? StateChanged;

    public SystemStateMonitor(bool pauseOnBattery = AppDefaults.PauseOnBattery)
    {
        _pauseOnBattery = pauseOnBattery;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        RefreshPowerState();
    }

    public void SetPauseOnBattery(bool enabled)
    {
        if (_pauseOnBattery == enabled)
            return;

        _pauseOnBattery = enabled;
        RefreshPowerState();
        StateChanged?.Invoke();
    }

    public void RefreshPowerState()
    {
        if (!GetSystemPowerStatus(out var status))
            return;

        var onBattery = status.ACLineStatus == 0;
        var batterySaver = (status.SystemStatusFlag & 1) != 0;
        IsPowerRestricted = batterySaver || (_pauseOnBattery && onBattery);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        IsSessionLocked = e.Reason switch
        {
            SessionSwitchReason.SessionLock => true,
            SessionSwitchReason.SessionUnlock => false,
            _ => IsSessionLocked
        };
        StateChanged?.Invoke();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            IsPowerRestricted = true;
            StateChanged?.Invoke();
            return;
        }

        RefreshPowerState();
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);
}
