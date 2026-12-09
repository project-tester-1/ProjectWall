using System.Runtime.InteropServices;

namespace ProjectWall.Renderer.Win32;

internal sealed partial class DesktopHostWindow : Form
{
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExTransparent = 0x00000020;
    private const uint SmtoNormal = 0x0000;
    private const uint SwpNoActivate = 0x0010;

    private readonly uint _taskbarCreatedMsg;
    private Rectangle _lastTargetBounds;
    private IntPtr _workerWHandle;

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

    public bool AttachToDesktop(Rectangle targetBounds)
    {
        _lastTargetBounds = targetBounds;
        _workerWHandle = ResolveWorkerW();
        if (_workerWHandle == IntPtr.Zero)
            return false;

        if (!IsHandleCreated)
            CreateHandle();

        SetParent(Handle, _workerWHandle);

        var origin = new POINT { X = targetBounds.Left, Y = targetBounds.Top };
        ScreenToClient(_workerWHandle, ref origin);

        SetWindowPos(
            Handle,
            IntPtr.Zero,
            origin.X,
            origin.Y,
            targetBounds.Width,
            targetBounds.Height,
            SwpNoActivate);

        Show();
        return true;
    }

    public void DetachFromDesktop()
    {
        if (IsHandleCreated)
        {
            SetParent(Handle, IntPtr.Zero);
            Hide();
        }
    }

    private static IntPtr ResolveWorkerW()
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
            return IntPtr.Zero;

        // 0x052C asks Progman to spawn the WorkerW layer behind desktop icons.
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
            return workerW;

        // Windows 11 24H2+ fallback: WorkerW may be a direct child of Progman.
        var childWorker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        return childWorker != IntPtr.Zero ? childWorker : progman;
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
