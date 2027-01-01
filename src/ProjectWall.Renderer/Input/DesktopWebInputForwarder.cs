using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ProjectWall.Renderer.Input;

internal sealed class DesktopWebInputForwarder : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int MK_LBUTTON = 0x0001;
    private const int MK_RBUTTON = 0x0002;
    private const int VK_SPACE = 0x20;
    private const int VK_LEFT = 0x25;
    private const int VK_UP = 0x26;
    private const int VK_RIGHT = 0x27;
    private const int VK_DOWN = 0x28;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;

    private readonly Func<Point, (nint TargetHwnd, Rectangle ScreenBounds)> _targetResolver;
    private readonly Action<Point, string, string>? _onGameKey;
    private readonly LowLevelHookProc _mouseHookProc;
    private readonly LowLevelHookProc? _keyHookProc;
    private nint _mouseHookHandle;
    private nint _keyHookHandle;
    private bool _leftDown;
    private bool _rightDown;
    private bool _disposed;

    public bool IsPaused { get; set; }

    public DesktopWebInputForwarder(
        Func<Point, (nint TargetHwnd, Rectangle ScreenBounds)> targetResolver,
        Action<Point, string, string>? onGameKey = null)
    {
        _targetResolver = targetResolver;
        _onGameKey = onGameKey;
        _mouseHookProc = MouseHookCallback;
        using var curProc = Process.GetCurrentProcess();
        using var curMod = curProc.MainModule;
        var modHandle = curMod is not null ? GetModuleHandle(curMod.ModuleName) : nint.Zero;
        _mouseHookHandle = SetWindowsHookEx(WH_MOUSE_LL, _mouseHookProc, modHandle, 0);

        if (_onGameKey is not null)
        {
            _keyHookProc = KeyboardHookCallback;
            _keyHookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _keyHookProc, modHandle, 0);
        }
    }

    private nint MouseHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && !_disposed)
        {
            try
            {
                var msg = (int)wParam;
                if (msg is WM_LBUTTONUP)
                    _leftDown = false;
                else if (msg is WM_RBUTTONUP)
                    _rightDown = false;

                if (!IsPaused && msg is WM_MOUSEMOVE or WM_LBUTTONDOWN or WM_LBUTTONUP or WM_RBUTTONDOWN or WM_RBUTTONUP or WM_MOUSEWHEEL)
                {
                    var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    var pt = new Point(info.pt.x, info.pt.y);
                    if (IsCursorOverDesktop(pt))
                    {
                        var (targetHwnd, bounds) = _targetResolver(pt);
                        if (targetHwnd != nint.Zero)
                        {
                            var lx = Math.Clamp(pt.X - bounds.Left, 0, Math.Max(0, bounds.Width - 1));
                            var ly = Math.Clamp(pt.Y - bounds.Top, 0, Math.Max(0, bounds.Height - 1));
                            var clientLParam = (nint)((ly << 16) | (lx & 0xFFFF));

                            switch (msg)
                            {
                                case WM_LBUTTONDOWN:
                                    _leftDown = true;
                                    PostMessage(targetHwnd, WM_LBUTTONDOWN, (nint)MK_LBUTTON, clientLParam);
                                    break;
                                case WM_LBUTTONUP:
                                    PostMessage(targetHwnd, WM_LBUTTONUP, nint.Zero, clientLParam);
                                    break;
                                case WM_RBUTTONDOWN:
                                    _rightDown = true;
                                    PostMessage(targetHwnd, WM_RBUTTONDOWN, (nint)MK_RBUTTON, clientLParam);
                                    break;
                                case WM_RBUTTONUP:
                                    PostMessage(targetHwnd, WM_RBUTTONUP, nint.Zero, clientLParam);
                                    break;
                                case WM_MOUSEWHEEL:
                                    var wheelDelta = (short)((info.mouseData >> 16) & 0xFFFF);
                                    var wParamWheel = (nint)((wheelDelta << 16) | BuildKeyState());
                                    PostMessage(targetHwnd, WM_MOUSEWHEEL, wParamWheel, (nint)((pt.Y << 16) | (pt.X & 0xFFFF)));
                                    break;
                                case WM_MOUSEMOVE:
                                    PostMessage(targetHwnd, WM_MOUSEMOVE, (nint)BuildKeyState(), clientLParam);
                                    break;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        return CallNextHookEx(_mouseHookHandle, nCode, wParam, lParam);
    }

    private nint KeyboardHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && !_disposed && !IsPaused && _onGameKey is not null)
        {
            try
            {
                var msg = (int)wParam;
                if (msg is WM_KEYDOWN or WM_SYSKEYDOWN && IsDesktopForeground() && !HasSystemModifiers())
                {
                    var vk = Marshal.ReadInt32(lParam);
                    if (TryMapGameKey(vk, out var key, out var code))
                    {
                        var pt = GetCursorPos(out var rawPt) ? new Point(rawPt.x, rawPt.y) : Point.Empty;
                        _onGameKey(pt, key, code);
                    }
                }
            }
            catch
            {
            }
        }

        return CallNextHookEx(_keyHookHandle, nCode, wParam, lParam);
    }

    private static bool TryMapGameKey(int vk, out string key, out string code)
    {
        switch (vk)
        {
            case VK_UP:    key = "ArrowUp"; code = "ArrowUp"; return true;
            case VK_DOWN:  key = "ArrowDown"; code = "ArrowDown"; return true;
            case VK_LEFT:  key = "ArrowLeft"; code = "ArrowLeft"; return true;
            case VK_RIGHT: key = "ArrowRight"; code = "ArrowRight"; return true;
            case 'W':      key = "w"; code = "KeyW"; return true;
            case 'A':      key = "a"; code = "KeyA"; return true;
            case 'S':      key = "s"; code = "KeyS"; return true;
            case 'D':      key = "d"; code = "KeyD"; return true;
            case 'R':      key = "r"; code = "KeyR"; return true;
            case VK_SPACE: key = " "; code = "Space"; return true;
            default:
                key = string.Empty;
                code = string.Empty;
                return false;
        }
    }

    private static bool HasSystemModifiers() =>
        (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0 ||
        (GetAsyncKeyState(VK_MENU) & 0x8000) != 0 ||
        (GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 ||
        (GetAsyncKeyState(VK_RWIN) & 0x8000) != 0;

    private static bool IsDesktopForeground()
    {
        var hwnd = GetForegroundWindow();
        return IsDesktopWindow(hwnd);
    }

    private int BuildKeyState()
    {
        var state = 0;
        if (_leftDown) state |= MK_LBUTTON;
        if (_rightDown) state |= MK_RBUTTON;
        return state;
    }

    private static bool IsCursorOverDesktop(Point pt) =>
        IsDesktopWindow(WindowFromPoint(new POINT { x = pt.X, y = pt.Y }));

    private static bool IsDesktopWindow(nint hwnd)
    {
        if (hwnd == nint.Zero)
            return false;

        var cls = GetWindowClassName(hwnd);
        if (cls is "Progman" or "WorkerW" or "SHELLDLL_DefView")
            return true;

        if (cls == "SysListView32")
        {
            var parent = GetParent(hwnd);
            if (parent != nint.Zero && GetWindowClassName(parent) == "SHELLDLL_DefView")
                return true;
        }

        return false;
    }

    private static string GetWindowClassName(nint hwnd)
    {
        var sb = new StringBuilder(64);
        _ = GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_mouseHookHandle != nint.Zero)
        {
            UnhookWindowsHookEx(_mouseHookHandle);
            _mouseHookHandle = nint.Zero;
        }
        if (_keyHookHandle != nint.Zero)
        {
            UnhookWindowsHookEx(_keyHookHandle);
            _keyHookHandle = nint.Zero;
        }
    }

    private delegate nint LowLevelHookProc(int nCode, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern nint GetParent(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, int msg, nint wParam, nint lParam);
}
