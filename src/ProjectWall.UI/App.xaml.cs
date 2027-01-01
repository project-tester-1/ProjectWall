using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using ProjectWall.Core;

namespace ProjectWall.UI;

public partial class App : Application
{
    private const int SwRestore = 9;
    private const string AppUserModelId = "ProjectWall.UI.App";
    private Mutex? _instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        try { SetCurrentProcessExplicitAppUserModelID(AppUserModelId); } catch { }

        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        _instanceMutex = new Mutex(true, $@"Local\{AppDefaults.TemporaryName}.UI.{sid}", out var createdNew);
        if (!createdNew)
        {
            BringExistingInstanceToFront();
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void BringExistingInstanceToFront()
    {
        var currentPid = Environment.ProcessId;
        foreach (var proc in Process.GetProcessesByName("ProjectWall.UI"))
        {
            if (proc.Id == currentPid || proc.MainWindowHandle == IntPtr.Zero)
                continue;

            ShowWindow(proc.MainWindowHandle, SwRestore);
            SetForegroundWindow(proc.MainWindowHandle);
            break;
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
}
