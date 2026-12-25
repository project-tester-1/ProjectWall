using System.Runtime.InteropServices;

namespace ProjectWall.Core.Desktop;

public static partial class DesktopIconsHelper
{
    private const int SwHide = 0;
    private const int SwShow = 5;
    private const uint WmCommand = 0x0111;
    private const int CmdToggleDesktopIcons = 0x7402;

    public static bool SetDesktopIconsVisible(bool visible)
    {
        var defView = FindShellDefView();
        if (defView == IntPtr.Zero)
            return false;

        if (!IsWindowVisible(defView))
            ShowWindow(defView, SwShow);

        var listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
        if (listView != IntPtr.Zero)
        {
            var currentlyVisible = IsWindowVisible(listView);
            if (currentlyVisible != visible)
                SendMessage(defView, WmCommand, new IntPtr(CmdToggleDesktopIcons), IntPtr.Zero);
            return true;
        }

        ShowWindow(defView, visible ? SwShow : SwHide);
        return true;
    }

    private static IntPtr FindShellDefView()
    {
        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            var direct = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (direct != IntPtr.Zero)
                return direct;
        }

        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            var defView = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                found = defView;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        return found;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
