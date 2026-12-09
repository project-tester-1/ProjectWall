using System.Runtime.InteropServices;
using Microsoft.Win32;
using ProjectWall.Core.Physics;

namespace ProjectWall.Renderer.Physics;

internal sealed partial class DesktopColliderTracker : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint EventSystemMoveSizeEnd = 0x000B;
    private const uint EventObjectLocationChange = 0x800B;
    private const uint WinEventOutOfContext = 0x0000;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const uint DwmwaExtendedFrameBounds = 9;
    private const uint DwmwaCloaked = 14;
    private const uint LvmGetItemCount = 0x1004;
    private const uint LvmGetItemRect = 0x100E;
    private const uint ProcessVmOperation = 0x0008;
    private const uint ProcessVmRead = 0x0010;
    private const uint ProcessVmWrite = 0x0020;
    private const uint MemCommit = 0x1000;
    private const uint MemReserve = 0x2000;
    private const uint MemRelease = 0x8000;
    private const uint PageReadWrite = 0x04;

    private readonly IntPtr _ownHostHwnd;
    private readonly WinEventDelegate _hookProc;
    private readonly IntPtr _foregroundHook;
    private readonly IntPtr _moveSizeHook;
    private readonly IntPtr _locationHook;
    private Rectangle _monitorBounds;
    private long _lastRefreshTick;
    private bool _disposed;

    public event Action<IReadOnlyList<ColliderRect>>? CollidersUpdated;

    public DesktopColliderTracker(IntPtr ownHostHwnd, Rectangle monitorBounds)
    {
        _ownHostHwnd = ownHostHwnd;
        _monitorBounds = monitorBounds;
        _hookProc = OnWinEvent;

        _foregroundHook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _hookProc, 0, 0, WinEventOutOfContext);
        _moveSizeHook = SetWinEventHook(EventSystemMoveSizeEnd, EventSystemMoveSizeEnd, IntPtr.Zero, _hookProc, 0, 0, WinEventOutOfContext);
        _locationHook = SetWinEventHook(EventObjectLocationChange, EventObjectLocationChange, IntPtr.Zero, _hookProc, 0, 0, WinEventOutOfContext);
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        RefreshNow();
    }

    public void UpdateMonitorBounds(Rectangle monitorBounds)
    {
        _monitorBounds = monitorBounds;
        RefreshNow(force: true);
    }

    public void RefreshNow(bool force = false)
    {
        if (_disposed)
            return;

        var now = Environment.TickCount64;
        if (!force && now - _lastRefreshTick < 100)
            return;

        _lastRefreshTick = now;

        var colliders = new List<ColliderRect>(64);
        CollectDesktopIconRects(colliders);
        CollectWindowRects(colliders);
        CollidersUpdated?.Invoke(colliders);
    }

    private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (idObject != 0 || hwnd == IntPtr.Zero || hwnd == _ownHostHwnd)
            return;

        RefreshNow(force: eventType != EventObjectLocationChange);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        _monitorBounds = Screen.PrimaryScreen?.Bounds ?? _monitorBounds;
        RefreshNow(force: true);
    }

    private void CollectWindowRects(List<ColliderRect> colliders)
    {
        EnumWindows((hwnd, _) =>
        {
            if (hwnd == _ownHostHwnd || !IsWindowVisible(hwnd) || IsIconic(hwnd))
                return true;

            if ((GetWindowLong(hwnd, GwlExStyle) & WsExToolWindow) != 0)
                return true;

            if (DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            var cls = GetClassNameSafe(hwnd);
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                return true;

            if (DwmGetWindowAttributeRect(hwnd, DwmwaExtendedFrameBounds, out var rect, Marshal.SizeOf<RECT>()) != 0)
            {
                if (!GetWindowRect(hwnd, out rect))
                    return true;
            }

            AddIfIntersectsMonitor(colliders, rect, isIcon: false);
            return true;
        }, IntPtr.Zero);
    }

    private void CollectDesktopIconRects(List<ColliderRect> colliders)
    {
        var listView = FindDesktopListView();
        if (listView == IntPtr.Zero)
            return;

        var count = (int)SendMessage(listView, LvmGetItemCount, IntPtr.Zero, IntPtr.Zero);
        if (count <= 0 || count > 512)
            return;

        GetWindowThreadProcessId(listView, out var pid);
        if (pid == 0)
            return;

        var processHandle = OpenProcess(ProcessVmOperation | ProcessVmRead | ProcessVmWrite, false, pid);
        if (processHandle == IntPtr.Zero)
            return;

        var rectSize = Marshal.SizeOf<RECT>();
        var remoteMem = VirtualAllocEx(processHandle, IntPtr.Zero, (nuint)rectSize, MemCommit | MemReserve, PageReadWrite);
        if (remoteMem == IntPtr.Zero)
        {
            CloseHandle(processHandle);
            return;
        }

        try
        {
            GetWindowRect(listView, out var lvScreenRect);
            var localBuffer = Marshal.AllocHGlobal(rectSize);
            try
            {
                for (var i = 0; i < count; i++)
                {
                    // LVIR_BOUNDS (0) must be written into RECT.Left before sending LVM_GETITEMRECT.
                    Marshal.WriteInt32(localBuffer, 0);
                    if (!WriteProcessMemory(processHandle, remoteMem, localBuffer, (nuint)rectSize, out _))
                        continue;

                    if (SendMessage(listView, LvmGetItemRect, (IntPtr)i, remoteMem) == IntPtr.Zero)
                        continue;

                    if (!ReadProcessMemory(processHandle, remoteMem, localBuffer, (nuint)rectSize, out _))
                        continue;

                    var itemRect = Marshal.PtrToStructure<RECT>(localBuffer);
                    var screenRect = new RECT
                    {
                        Left = lvScreenRect.Left + itemRect.Left,
                        Top = lvScreenRect.Top + itemRect.Top,
                        Right = lvScreenRect.Left + itemRect.Right,
                        Bottom = lvScreenRect.Top + itemRect.Bottom
                    };

                    AddIfIntersectsMonitor(colliders, screenRect, isIcon: true);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(localBuffer);
            }
        }
        finally
        {
            VirtualFreeEx(processHandle, remoteMem, 0, MemRelease);
            CloseHandle(processHandle);
        }
    }

    private void AddIfIntersectsMonitor(List<ColliderRect> colliders, RECT screenRect, bool isIcon)
    {
        var rect = Rectangle.FromLTRB(screenRect.Left, screenRect.Top, screenRect.Right, screenRect.Bottom);
        var clipped = Rectangle.Intersect(rect, _monitorBounds);
        if (clipped.Width <= 4 || clipped.Height <= 4)
            return;

        colliders.Add(new ColliderRect(
            clipped.Left - _monitorBounds.Left,
            clipped.Top - _monitorBounds.Top,
            clipped.Right - _monitorBounds.Left,
            clipped.Bottom - _monitorBounds.Top,
            isIcon));
    }

    private static IntPtr FindDesktopListView()
    {
        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            var defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
                return FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        }

        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            var defView = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                found = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);

        return found;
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
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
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

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hWnd);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hWnd, int nIndex);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr hWnd, char* lpClassName, int nMaxCount);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static partial int DwmGetWindowAttributeRect(IntPtr hwnd, uint dwAttribute, out RECT pvAttribute, int cbAttribute);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, nuint dwSize, uint flAllocationType, uint flProtect);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, nuint dwSize, uint dwFreeType);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, IntPtr lpBuffer, nuint nSize, out nuint lpNumberOfBytesWritten);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, IntPtr lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);
}
