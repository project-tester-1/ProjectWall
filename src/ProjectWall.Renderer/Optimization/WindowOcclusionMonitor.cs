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

    private readonly IntPtr _ownHostHwnd;
    private readonly Rectangle _monitorBounds;
    private readonly WinEventDelegate _hookProc;
    private readonly IntPtr _foregroundHook;
    private readonly IntPtr _locationHook;
    private readonly IntPtr _moveSizeHook;
    private readonly System.Windows.Forms.Timer _locationDebounceTimer;
    private bool _disposed;

    public bool IsOccluded { get; private set; }
    public event Action<bool>? OcclusionChanged;

    public WindowOcclusionMonitor(IntPtr ownHostHwnd, Rectangle monitorBounds)
    {
        _ownHostHwnd = ownHostHwnd;
        _monitorBounds = monitorBounds;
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

    public void EvaluateNow()
    {
        if (_disposed)
            return;

        var occluded = IsFullscreenNotificationState() || IsAnyWindowCoveringMonitor();
        if (occluded != IsOccluded)
        {
            IsOccluded = occluded;
            OcclusionChanged?.Invoke(occluded);
        }
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (idObject != 0 || hwnd == IntPtr.Zero || hwnd == _ownHostHwnd || _disposed)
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

    private bool IsAnyWindowCoveringMonitor()
    {
        var covered = false;
        EnumWindows((hwnd, _) =>
        {
            if (hwnd == _ownHostHwnd || !IsWindowVisible(hwnd) || IsIconic(hwnd))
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

            var intersection = Rectangle.Intersect(winRect, _monitorBounds);
            var monitorArea = (long)_monitorBounds.Width * _monitorBounds.Height;
            var coveredArea = (long)intersection.Width * intersection.Height;

            // Consider the monitor occluded when a maximized window covers the work area (>=85% of monitor)
            // or a non-maximized/fullscreen window covers at least 95% of the monitor.
            var isMaximizedOnMonitor = IsZoomed(hwnd) && coveredArea * 100 >= monitorArea * 85;
            var isFullscreenCover = coveredArea * 100 >= monitorArea * 95;
            if (monitorArea > 0 && (isMaximizedOnMonitor || isFullscreenCover))
            {
                covered = true;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return covered;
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
