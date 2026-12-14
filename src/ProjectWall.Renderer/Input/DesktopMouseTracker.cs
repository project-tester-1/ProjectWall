using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectWall.Renderer.Input;

internal sealed partial class DesktopMouseTracker : NativeWindow, IDisposable
{
    private const int WmInput = 0x00FF;
    private const uint RidInput = 0x10000003;
    private const uint RidevInputsink = 0x00000100;
    private const uint RidevRemove = 0x00000001;
    private const ushort RimTypeMouse = 0;
    private const ushort RiMouseLeftButtonDown = 0x0001;
    private static readonly IntPtr HwndMessage = new(-3);

    private readonly Stopwatch _clickClock = Stopwatch.StartNew();
    private Rectangle _canvasBounds;
    private float _cursorX = 0.5f;
    private float _cursorY = 0.5f;
    private float _lastClickX = 0.5f;
    private float _lastClickY = 0.5f;
    private double _lastClickSeconds = -10.0;
    private float _velocityX;
    private float _velocityY;
    private bool _registered;
    private bool _disposed;

    public bool IsPaused { get; set; }

    public DesktopMouseTracker(Rectangle canvasBounds)
    {
        _canvasBounds = canvasBounds;
        var cp = new CreateParams
        {
            Caption = "ProjectWallRawMouseSink",
            Parent = HwndMessage
        };
        CreateHandle(cp);

        var rid = new RAWINPUTDEVICE
        {
            usUsagePage = 0x01,
            usUsage = 0x02,
            dwFlags = RidevInputsink,
            hwndTarget = Handle
        };
        _registered = RegisterRawInputDevices([rid], 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public void UpdateBounds(Rectangle bounds) => _canvasBounds = bounds;

    public (float X, float Y, float ClickX, float ClickY, float ClickAge, float VelX, float VelY) Sample()
    {
        if (!IsPaused)
        {
            var pt = Cursor.Position;
            var w = Math.Max(1, _canvasBounds.Width);
            var h = Math.Max(1, _canvasBounds.Height);
            var nx = Math.Clamp((float)(pt.X - _canvasBounds.Left) / w, 0f, 1f);
            var ny = Math.Clamp((float)(pt.Y - _canvasBounds.Top) / h, 0f, 1f);

            var dx = nx - _cursorX;
            var dy = ny - _cursorY;
            _cursorX += dx * 0.35f;
            _cursorY += dy * 0.35f;
            _velocityX = _velocityX * 0.8f + dx * 0.2f;
            _velocityY = _velocityY * 0.8f + dy * 0.2f;
        }

        var clickAge = (float)Math.Max(0.0, _clickClock.Elapsed.TotalSeconds - _lastClickSeconds);
        return (_cursorX, _cursorY, _lastClickX, _lastClickY, clickAge, _velocityX, _velocityY);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmInput && !IsPaused && !_disposed)
            ProcessRawInput(m.LParam);

        base.WndProc(ref m);
    }

    private void ProcessRawInput(IntPtr hRawInput)
    {
        uint size = 0;
        var headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        if (GetRawInputData(hRawInput, RidInput, IntPtr.Zero, ref size, headerSize) != 0 || size == 0 || size > 256)
            return;

        Span<byte> buf = stackalloc byte[(int)size];
        unsafe
        {
            fixed (byte* pBuf = buf)
            {
                if (GetRawInputData(hRawInput, RidInput, (IntPtr)pBuf, ref size, headerSize) != size)
                    return;

                var header = *(RAWINPUTHEADER*)pBuf;
                if (header.dwType != RimTypeMouse || size < headerSize + (uint)Marshal.SizeOf<RAWMOUSE>())
                    return;

                var mouse = *(RAWMOUSE*)(pBuf + headerSize);
                if ((mouse.usButtonFlags & RiMouseLeftButtonDown) != 0)
                {
                    var pt = Cursor.Position;
                    var w = Math.Max(1, _canvasBounds.Width);
                    var h = Math.Max(1, _canvasBounds.Height);
                    _lastClickX = Math.Clamp((float)(pt.X - _canvasBounds.Left) / w, 0f, 1f);
                    _lastClickY = Math.Clamp((float)(pt.Y - _canvasBounds.Top) / h, 0f, 1f);
                    _lastClickSeconds = _clickClock.Elapsed.TotalSeconds;
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_registered)
        {
            var rid = new RAWINPUTDEVICE
            {
                usUsagePage = 0x01,
                usUsage = 0x02,
                dwFlags = RidevRemove,
                hwndTarget = IntPtr.Zero
            };
            RegisterRawInputDevices([rid], 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
            _registered = false;
        }

        if (Handle != IntPtr.Zero)
            DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct RAWMOUSE
    {
        [FieldOffset(0)] public ushort usFlags;
        [FieldOffset(4)] public ushort usButtonFlags;
        [FieldOffset(6)] public ushort usButtonData;
        [FieldOffset(12)] public int lLastX;
        [FieldOffset(16)] public int lLastY;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterRawInputDevices(
        [In] RAWINPUTDEVICE[] pRawInputDevices,
        uint uiNumDevices,
        uint cbSize);

    [LibraryImport("user32.dll")]
    private static partial uint GetRawInputData(
        IntPtr hRawInput,
        uint uiCommand,
        IntPtr pData,
        ref uint pcbSize,
        uint cbSizeHeader);
}
