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
            return;

        ApplicationConfiguration.Initialize();
        var paths = new AppPaths();
        var initialPath = args.Length > 0 ? args[0] : null;
        using var context = new TrayApplicationContext(paths, initialPath);
        Application.Run(context);
    }
}
