using System.Runtime.InteropServices;

namespace ProjectWall.Renderer.Win32;

internal sealed partial class DesktopHostWindow : Form
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const int WsChild = 0x40000000;
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;
    private const uint LwaAlpha = 0x00000002;
    private const uint SmtoNormal = 0x0000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    private readonly uint _taskbarCreatedMsg;
    private Rectangle _lastTargetBounds;
    private IntPtr _workerWHandle;
    private bool _attachedToProgman;

    public DesktopHostWindow(Rectangle targetBounds)
    {
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
        _lastTargetBounds = targetBounds;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        Bounds = targetBounds;
    }

    protected override void WndProc(ref Message m)
    {
        if (_taskbarCreatedMsg != 0 && m.Msg == _taskbarCreatedMsg)
            AttachToDesktop(_lastTargetBounds);

        base.WndProc(ref m);
    }

    protected override void SetVisibleCore(bool value)
    {
        base.SetVisibleCore(value);
        if (value && IsHandleCreated)
        {
            if (_workerWHandle == IntPtr.Zero || !IsWindow(_workerWHandle))
                AttachToDesktop(_lastTargetBounds);
            else
                EnsureBehindShellDefView();
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WsExToolWindow | WsExNoActivate | WsExTransparent;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    public Rectangle ScreenBounds => _lastTargetBounds;

    public bool AttachToDesktop(Rectangle targetBounds)
    {
        _lastTargetBounds = targetBounds;
        (_workerWHandle, _attachedToProgman) = ResolveWorkerW();
        if (_workerWHandle == IntPtr.Zero)
            return false;

        if (!IsHandleCreated)
            CreateHandle();

        if (_attachedToProgman)
        {
            // Windows 11 24H2+ Progman uses WS_EX_NOREDIRECTIONBITMAP; child hosts must be layered WS_CHILD windows.
            var style = GetWindowLong(Handle, GwlStyle);
            SetWindowLong(Handle, GwlStyle, (style & ~WsPopup) | WsChild);

            var exStyle = GetWindowLong(Handle, GwlExStyle);
            SetWindowLong(Handle, GwlExStyle, exStyle | WsExLayered | WsExToolWindow | WsExNoActivate | WsExTransparent);
            SetLayeredWindowAttributes(Handle, 0, 255, LwaAlpha);
        }

        SetParent(Handle, _workerWHandle);

        var origin = new POINT { X = targetBounds.Left, Y = targetBounds.Top };
        ScreenToClient(_workerWHandle, ref origin);

        var insertAfter = ResolveInsertAfter(_workerWHandle);
        SetWindowPos(
            Handle,
            insertAfter,
            origin.X,
            origin.Y,
            targetBounds.Width,
            targetBounds.Height,
            SwpNoActivate | SwpFrameChanged);

        Show();
        EnsureBehindShellDefView();
        return true;
    }

    private void EnsureBehindShellDefView()
    {
        var insertAfter = ResolveInsertAfter(_workerWHandle);
        if (insertAfter == IntPtr.Zero)
        {
            // Never pass IntPtr.Zero (HWND_TOP) or desktop icons would be covered.
            insertAfter = new IntPtr(1); // HWND_BOTTOM
        }

        SetWindowPos(
            Handle,
            insertAfter,
            0,
            0,
            0,
            0,
            SwpNoActivate | SwpNoMove | SwpNoSize);
    }

    private static IntPtr ResolveInsertAfter(IntPtr parentHandle)
    {
        if (parentHandle == IntPtr.Zero)
            return IntPtr.Zero;

        // Place directly after SHELLDLL_DefView (below icons, above Progman/WorkerW static wallpaper).
        return FindWindowEx(parentHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
    }

    public void DetachFromDesktop()
    {
        if (IsHandleCreated)
        {
            SetParent(Handle, IntPtr.Zero);
            Hide();
        }
    }

    private static (IntPtr Handle, bool IsProgman) ResolveWorkerW()
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
            return (IntPtr.Zero, false);

        // Classic Windows 10 / 11 (pre-24H2) spawns a top-level WorkerW sibling behind SHELLDLL_DefView.
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SmtoNormal, 1000, out _);

        IntPtr workerW = IntPtr.Zero;
        EnumWindows((topHandle, _) =>
        {
            var defView = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                workerW = FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (workerW != IntPtr.Zero)
            return (workerW, false);

        // Windows 11 24H2+ Raised Desktop: ensure WorkerW is initialized under Progman, then attach directly to Progman behind SHELLDLL_DefView.
        SendMessageTimeout(progman, 0x052C, new IntPtr(0x0D), new IntPtr(0x01), SmtoNormal, 1000, out _);
        return (progman, true);
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string lpString);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindow(IntPtr hWnd);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static partial IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam,
        uint fuFlags,
        uint uTimeout,
        out IntPtr lpdwResult);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hWnd, int nIndex);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);
}
