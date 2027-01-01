using System.Runtime.InteropServices;

namespace ProjectWall.Renderer.Optimization;

internal sealed partial class WindowOcclusionMonitor : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint EventSystemMoveSizeEnd = 0x000B;
    private const uint EventObjectLocationChange = 0x800B;
    private const uint WinEventOutOfContext = 0x0000;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const uint DwmwaExtendedFrameBounds = 9;
    private const uint DwmwaCloaked = 14;

    private readonly HashSet<IntPtr> _ownHostHwnds = [];
    private readonly List<Rectangle> _monitorBounds = [];
    private bool[] _monitorOccluded = [];
    private readonly WinEventDelegate _hookProc;
    private readonly IntPtr _foregroundHook;
    private readonly IntPtr _locationHook;
    private readonly IntPtr _moveSizeHook;
    private readonly System.Windows.Forms.Timer _locationDebounceTimer;
    private bool _disposed;

    public bool IsOccluded { get; private set; }
    public event Action<bool>? OcclusionChanged;
    public event Action? PerMonitorOcclusionChanged;

    public WindowOcclusionMonitor(IntPtr ownHostHwnd, Rectangle monitorBounds)
    {
        if (ownHostHwnd != IntPtr.Zero)
            _ownHostHwnds.Add(ownHostHwnd);
        _monitorBounds.Add(monitorBounds);
        _monitorOccluded = new bool[1];
        _hookProc = OnWinEvent;
        _locationDebounceTimer = new System.Windows.Forms.Timer { Interval = 200 };
        _locationDebounceTimer.Tick += (_, _) =>
        {
            _locationDebounceTimer.Stop();
            EvaluateNow();
        };

        _foregroundHook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _hookProc, 0, 0, WinEventOutOfContext);
        _moveSizeHook = SetWinEventHook(EventSystemMoveSizeEnd, EventSystemMoveSizeEnd, IntPtr.Zero, _hookProc, 0, 0, WinEventOutOfContext);
        _locationHook = SetWinEventHook(EventObjectLocationChange, EventObjectLocationChange, IntPtr.Zero, _hookProc, 0, 0, WinEventOutOfContext);

        EvaluateNow();
    }

    public void UpdateMonitorTargets(IEnumerable<IntPtr> ownHwnds, IReadOnlyList<Rectangle> bounds)
    {
        _ownHostHwnds.Clear();
        foreach (var h in ownHwnds)
        {
            if (h != IntPtr.Zero)
                _ownHostHwnds.Add(h);
        }

        _monitorBounds.Clear();
        _monitorBounds.AddRange(bounds);
        _monitorOccluded = new bool[Math.Max(1, _monitorBounds.Count)];
        EvaluateNow();
    }

    public bool IsMonitorOccluded(int monitorIndex)
    {
        if (_monitorOccluded.Length == 0)
            return IsOccluded;

        return monitorIndex >= 0 && monitorIndex < _monitorOccluded.Length
            ? _monitorOccluded[monitorIndex]
            : IsOccluded;
    }

    public void EvaluateNow()
    {
        if (_disposed || _monitorBounds.Count == 0)
            return;

        var fullscreen = IsFullscreenNotificationState();
        var nextPerMonitor = new bool[_monitorBounds.Count];
        if (fullscreen)
        {
            Array.Fill(nextPerMonitor, true);
        }
        else
        {
            EvaluateCoveringWindows(nextPerMonitor);
        }

        var perChanged = _monitorOccluded.Length != nextPerMonitor.Length;
        if (!perChanged)
        {
            for (var i = 0; i < nextPerMonitor.Length; i++)
            {
                if (_monitorOccluded[i] != nextPerMonitor[i])
                {
                    perChanged = true;
                    break;
                }
            }
        }
        _monitorOccluded = nextPerMonitor;

        var allOccluded = nextPerMonitor.All(x => x);
        if (allOccluded != IsOccluded)
        {
            IsOccluded = allOccluded;
            OcclusionChanged?.Invoke(allOccluded);
        }

        if (perChanged)
            PerMonitorOcclusionChanged?.Invoke();
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (idObject != 0 || hwnd == IntPtr.Zero || _ownHostHwnds.Contains(hwnd) || _disposed)
            return;

        if (eventType == EventObjectLocationChange)
        {
            _locationDebounceTimer.Stop();
            _locationDebounceTimer.Start();
            return;
        }

        _locationDebounceTimer.Stop();
        EvaluateNow();
    }

    private static bool IsFullscreenNotificationState()
    {
        if (SHQueryUserNotificationState(out var state) != 0)
            return false;

        // 2 = QUNS_BUSY (fullscreen app), 3 = QUNS_RUNNING_D3D_FULL_SCREEN, 4 = QUNS_PRESENTATION_MODE
        return state is 2 or 3 or 4;
    }

    private void EvaluateCoveringWindows(bool[] nextPerMonitor)
    {
        var remaining = nextPerMonitor.Length;
        EnumWindows((hwnd, _) =>
        {
            if (_ownHostHwnds.Contains(hwnd) || !IsWindowVisible(hwnd) || IsIconic(hwnd))
                return true;

            var exStyle = GetWindowLong(hwnd, GwlExStyle);
            if ((exStyle & WsExToolWindow) != 0)
                return true;

            if (DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            var className = GetClassNameSafe(hwnd);
            if (className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                return true;

            if (DwmGetWindowAttributeRect(hwnd, DwmwaExtendedFrameBounds, out var rect, Marshal.SizeOf<RECT>()) != 0)
            {
                if (!GetWindowRect(hwnd, out rect))
                    return true;
            }

            var winRect = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (winRect.Width <= 0 || winRect.Height <= 0)
                return true;

            var isZoomed = IsZoomed(hwnd);
            for (var i = 0; i < _monitorBounds.Count; i++)
            {
                if (nextPerMonitor[i])
                    continue;

                var mon = _monitorBounds[i];
                var intersection = Rectangle.Intersect(winRect, mon);
                var monitorArea = (long)mon.Width * mon.Height;
                var coveredArea = (long)intersection.Width * intersection.Height;

                var isMaximizedOnMonitor = isZoomed && coveredArea * 100 >= monitorArea * 85;
                var isFullscreenCover = coveredArea * 100 >= monitorArea * 95;
                if (monitorArea > 0 && (isMaximizedOnMonitor || isFullscreenCover))
                {
                    nextPerMonitor[i] = true;
                    remaining--;
                    if (remaining <= 0)
                        return false;
                }
            }

            return true;
        }, IntPtr.Zero);
    }

    private static unsafe string GetClassNameSafe(IntPtr hwnd)
    {
        char* buffer = stackalloc char[64];
        var len = GetClassName(hwnd, buffer, 64);
        return len > 0 ? new string(buffer, 0, len) : string.Empty;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _locationDebounceTimer.Stop();
        _locationDebounceTimer.Dispose();
        if (_foregroundHook != IntPtr.Zero) UnhookWinEvent(_foregroundHook);
        if (_moveSizeHook != IntPtr.Zero) UnhookWinEvent(_moveSizeHook);
        if (_locationHook != IntPtr.Zero) UnhookWinEvent(_locationHook);
    }

    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(IntPtr hWinEventHook);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int pquns);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(IntPtr hWnd);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hWnd, int nIndex);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr hWnd, char* lpClassName, int nMaxCount);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static partial int DwmGetWindowAttributeRect(IntPtr hwnd, uint dwAttribute, out RECT pvAttribute, int cbAttribute);
}
