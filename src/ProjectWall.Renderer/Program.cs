using System.Diagnostics;
using System.Security.Principal;
using ProjectWall.Core;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Tray;

namespace ProjectWall.Renderer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        using var instanceMutex = new Mutex(true, $@"Local\{AppDefaults.TemporaryName}.Renderer.{sid}", out var createdNew);
        if (!createdNew)
        {
            LaunchUiIfPresent();
            return;
        }

        ApplicationConfiguration.Initialize();
        var paths = new AppPaths();
        var initialPath = args.Length > 0 ? args[0] : null;
        using var context = new TrayApplicationContext(paths, initialPath);
        Application.Run(context);
    }

    private static void LaunchUiIfPresent()
    {
        var baseDir = AppContext.BaseDirectory;
        var direct = Path.Combine(baseDir, "ProjectWall.UI.exe");
        string? uiExe = File.Exists(direct) ? direct : null;

        if (uiExe is null)
        {
            var dir = new DirectoryInfo(baseDir);
            for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
            {
                var release = Path.Combine(dir.FullName, "src", "ProjectWall.UI", "bin", "x64", "Release", "net10.0-windows", "win-x64", "ProjectWall.UI.exe");
                if (File.Exists(release)) { uiExe = release; break; }
            }
        }

        if (uiExe is not null)
            Process.Start(new ProcessStartInfo { FileName = uiExe, UseShellExecute = false });
    }
}
