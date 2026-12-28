using System.Diagnostics;
using System.Security.Principal;
using ProjectWall.Core;
using ProjectWall.Core.Security;
using ProjectWall.Core.Storage;
using ProjectWall.Renderer.Tray;

namespace ProjectWall.Renderer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length >= 2 && string.Equals(args[0], "--import-web", StringComparison.OrdinalIgnoreCase))
        {
            var cliPaths = new AppPaths();
            var settings = AppSettings.Load(cliPaths);
            using var store = new WebWallpaperStore(cliPaths);
            var res = WebWallpaperImporter.ImportFolder(cliPaths, store, args[1], settings.AllowUnscannedImports);
            Console.WriteLine(res.Success ? $"OK:{res.Entry?.Id}:{res.Message}" : $"ERR:{res.Message}");
            Environment.ExitCode = res.Success ? 0 : 1;
            return;
        }

        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "default";
        using var instanceMutex = new Mutex(true, $@"Local\{AppDefaults.TemporaryName}.Renderer.{sid}", out var createdNew);
        if (!createdNew)
        {
            LaunchUiIfPresent();
            return;
        }

        var paths = new AppPaths();
        try
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => LogFatalStartup(paths, e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    LogFatalStartup(paths, ex);
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                LogFatalStartup(paths, e.Exception);
                e.SetObserved();
            };

            ApplicationConfiguration.Initialize();
            var initialPath = args.Length > 0 ? args[0] : null;
            using var context = new TrayApplicationContext(paths, initialPath);
            Application.Run(context);
        }
        catch (Exception ex)
        {
            LogFatalStartup(paths, ex);
        }
    }

    private static void LogFatalStartup(AppPaths paths, Exception ex)
    {
        try
        {
            paths.EnsureDirectoriesExist();
            var logFile = Path.Combine(paths.LogsDir, "renderer_startup.log");
            var line = $"{DateTimeOffset.UtcNow:O} {ex.GetType().Name}: {ex.Message}{Environment.NewLine}";
            File.AppendAllText(logFile, line);
        }
        catch
        {
        }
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
