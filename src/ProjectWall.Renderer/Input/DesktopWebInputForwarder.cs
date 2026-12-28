using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ProjectWall.Renderer.Input;

internal sealed class DesktopWebInputForwarder : IDisposable
{
    private const int WH_MOUSE_LL = 14;
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int MK_LBUTTON = 0x0001;
    private const int MK_RBUTTON = 0x0002;

    private readonly Func<Point, (nint TargetHwnd, Rectangle ScreenBounds)> _targetResolver;
    private readonly LowLevelMouseProc _hookProc;
    private nint _hookHandle;
    private bool _leftDown;
    private bool _rightDown;
    private bool _disposed;

    public bool IsPaused { get; set; }

    public DesktopWebInputForwarder(Func<Point, (nint TargetHwnd, Rectangle ScreenBounds)> targetResolver)
    {
        _targetResolver = targetResolver;
        _hookProc = HookCallback;
        using var curProc = Process.GetCurrentProcess();
        using var curMod = curProc.MainModule;
        var modHandle = curMod is not null ? GetModuleHandle(curMod.ModuleName) : nint.Zero;
        _hookHandle = SetWindowsHookEx(WH_MOUSE_LL, _hookProc, modHandle, 0);
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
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

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private int BuildKeyState()
    {
        var state = 0;
        if (_leftDown) state |= MK_LBUTTON;
        if (_rightDown) state |= MK_RBUTTON;
        return state;
    }

    private static bool IsCursorOverDesktop(Point pt)
    {
        var hwnd = WindowFromPoint(new POINT { x = pt.X, y = pt.Y });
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
        if (_hookHandle != nint.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = nint.Zero;
        }
    }

    private delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);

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
    private static extern nint SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern nint GetParent(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, int msg, nint wParam, nint lParam);
}
