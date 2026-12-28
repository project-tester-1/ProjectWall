using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using ProjectWall.Core.Watchdog;

namespace ProjectWall.Renderer.Optimization;

internal sealed partial class ResourceWatchdog : IDisposable
{
    private readonly WatchdogEvaluator _evaluator;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Process _currentProcess;
    private readonly List<PerformanceCounter> _gpuCounters = [];
    private readonly Lock _gpuLock = new();
    private DateTimeOffset _lastGpuRefreshUtc = DateTimeOffset.UtcNow;
    private int _gpuRefreshInFlight;
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;
    private double _latestCpuPercent;
    private double _latestGpuPercent;
    private bool _disposed;

    public double LatestCpuPercent => _latestCpuPercent;
    public double LatestGpuPercent => _latestGpuPercent;

    public event Action<WatchdogAction, double, double, double>? ActionTriggered;
    public event Action? Heartbeat;

    public ResourceWatchdog(WatchdogPolicy? policy = null)
    {
        _evaluator = new WatchdogEvaluator(policy);
        _currentProcess = Process.GetCurrentProcess();
        SampleCpuPercent();
        _ = Task.Run(InitializeGpuCounters);

        _timer = new System.Windows.Forms.Timer { Interval = 2500 };
        _timer.Tick += OnTick;
        _timer.Start();
    }

    public void Reset() => _evaluator.ResetRamStop();

    private void OnTick(object? sender, EventArgs e)
    {
        if (_disposed)
            return;

        _currentProcess.Refresh();
        var ramMb = _currentProcess.WorkingSet64 / (1024.0 * 1024.0);
        var cpuPercent = SampleCpuPercent();
        var gpuPercent = SampleGpuPercent();
        _latestCpuPercent = cpuPercent;
        _latestGpuPercent = gpuPercent;

        var now = DateTimeOffset.UtcNow;
        if ((now - _lastGpuRefreshUtc).TotalSeconds >= 15 &&
            Interlocked.CompareExchange(ref _gpuRefreshInFlight, 1, 0) == 0)
        {
            _lastGpuRefreshUtc = now;
            _ = Task.Run(() =>
            {
                try { InitializeGpuCounters(); }
                finally { Interlocked.Exchange(ref _gpuRefreshInFlight, 0); }
            });
        }

        var action = _evaluator.Evaluate(cpuPercent, gpuPercent, ramMb, now);
        Heartbeat?.Invoke();
        if (action != WatchdogAction.None)
            ActionTriggered?.Invoke(action, cpuPercent, gpuPercent, ramMb);
    }

    internal void InitializeGpuCounters()
    {
        var counters = new List<PerformanceCounter>();
        try
        {
            if (!PerformanceCounterCategory.Exists("GPU Engine"))
                return;

            var category = new PerformanceCounterCategory("GPU Engine");
            foreach (var instance in category.GetInstanceNames())
            {
                if (!instance.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                    continue;

                var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", instance, readOnly: true);
                _ = counter.NextValue();
                counters.Add(counter);
                if (counters.Count >= 16)
                    break;
            }

            lock (_gpuLock)
            {
                if (_disposed)
                {
                    foreach (var counter in counters)
                        counter.Dispose();
                    return;
                }

                foreach (var oldCounter in _gpuCounters)
                    oldCounter.Dispose();
                _gpuCounters.Clear();
                _gpuCounters.AddRange(counters);
            }
        }
        catch
        {
            foreach (var counter in counters)
                counter.Dispose();
            DisposeGpuCounters();
        }
    }

    internal double SampleGpuPercent()
    {
        lock (_gpuLock)
        {
            if (_disposed || _gpuCounters.Count == 0)
                return 0.0;

            var total = 0.0;
            for (var i = 0; i < _gpuCounters.Count; i++)
            {
                try
                {
                    total += _gpuCounters[i].NextValue();
                }
                catch
                {
                    // Instance may disappear when a process exits; ignore safely.
                }
            }

            return Math.Clamp(total, 0.0, 100.0);
        }
    }

    private double SampleCpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return 0.0;

        var idleVal = ToUInt64(idle);
        var kernelVal = ToUInt64(kernel);
        var userVal = ToUInt64(user);

        if (!_hasCpuBaseline)
        {
            _prevIdle = idleVal;
            _prevKernel = kernelVal;
            _prevUser = userVal;
            _hasCpuBaseline = true;
            return 0.0;
        }

        var idleDelta = idleVal - _prevIdle;
        var kernelDelta = kernelVal - _prevKernel;
        var userDelta = userVal - _prevUser;

        _prevIdle = idleVal;
        _prevKernel = kernelVal;
        _prevUser = userVal;

        var total = kernelDelta + userDelta;
        if (total == 0)
            return 0.0;

        return Math.Clamp((total - idleDelta) * 100.0 / total, 0.0, 100.0);
    }

    private void DisposeGpuCounters()
    {
        lock (_gpuLock)
        {
            foreach (var counter in _gpuCounters)
                counter.Dispose();
            _gpuCounters.Clear();
        }
    }

    private static ulong ToUInt64(FILETIME ft) => ((ulong)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;

    public void Dispose()
    {
        lock (_gpuLock)
        {
            if (_disposed)
                return;

            _disposed = true;
            foreach (var counter in _gpuCounters)
                counter.Dispose();
            _gpuCounters.Clear();
        }

        _timer.Stop();
        _timer.Dispose();
        _currentProcess.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    public (double CpuPercent, double GpuPercent, double RamPercent, double RamUsedGb, double RamTotalGb, string NetworkType) SampleSystemTelemetry()
    {
        var cpu = _latestCpuPercent;
        var gpu = _latestGpuPercent;
        double ramPct = 0, ramUsedGb = 0, ramTotalGb = 0;

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem) && mem.ullTotalPhys > 0)
        {
            ramTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            ramUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            ramPct = Math.Clamp(mem.dwMemoryLoad, 0u, 100u);
        }

        var netType = "OFFLINE";
        try
        {
            if (NetworkInterface.GetIsNetworkAvailable())
            {
                var up = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                                n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .ToList();

                if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                n.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet))
                    netType = "ETHERNET";
                else if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211))
                    netType = "WI-FI";
                else if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wwanpp ||
                                     n.NetworkInterfaceType == NetworkInterfaceType.Wwanpp2))
                    netType = "CELLULAR";
                else if (up.Count > 0)
                    netType = "ONLINE";
            }
        }
        catch
        {
        }

        return (cpu, gpu, ramPct, ramUsedGb, ramTotalGb, netType);
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessWorkingSetSize(IntPtr hProcess, nint dwMinimumWorkingSetSize, nint dwMaximumWorkingSetSize);

    public static void TrimProcessMemory()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        try
        {
            using var proc = Process.GetCurrentProcess();
            SetProcessWorkingSetSize(proc.Handle, -1, -1);
        }
        catch
        {
        }
    }
}
