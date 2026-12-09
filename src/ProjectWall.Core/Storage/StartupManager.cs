using Microsoft.Win32;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Storage;

public static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void ApplyStartupSetting(AppPaths paths, bool enabled, string rendererExePath)
    {
        // Portable mode must leave zero registry entries behind.
        if (paths.IsPortable)
            return;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key is null)
                return;

            if (enabled && File.Exists(rendererExePath))
            {
                key.SetValue(AppDefaults.TemporaryName, $"\"{Path.GetFullPath(rendererExePath)}\"");
            }
            else
            {
                key.DeleteValue(AppDefaults.TemporaryName, throwOnMissingValue: false);
            }
        }
        catch
        {
        }
    }
}
