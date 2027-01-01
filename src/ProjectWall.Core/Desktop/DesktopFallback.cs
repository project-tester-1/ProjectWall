using System.Runtime.InteropServices;

namespace ProjectWall.Core.Desktop;

public static partial class DesktopFallback
{
    private const uint SpiSetDeskWallpaper = 0x0014;
    private const uint SpiGetDeskWallpaper = 0x0073;
    private const uint SpifUpdateIniFile = 0x01;
    private const uint SpifSendChange = 0x02;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SystemParametersInfoGet(uint uiAction, uint uiParam, char* pvParam, uint fWinIni);

    public static unsafe string? GetCurrentWindowsWallpaperPath()
    {
        try
        {
            const int maxChars = 520;
            var buffer = stackalloc char[maxChars];
            if (!SystemParametersInfoGet(SpiGetDeskWallpaper, maxChars, buffer, 0))
                return null;

            var path = new string(buffer).TrimEnd('\0');
            return !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? path : null;
        }
        catch
        {
            return null;
        }
    }

    public static string? GetWindowsDefaultWallpaperPath()
    {
        try
        {
            var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var candidates = new[]
            {
                Path.Combine(winDir, "Web", "Wallpaper", "Windows", "img0.jpg"),
                Path.Combine(winDir, "Web", "Wallpaper", "Spotlight", "img50.jpg"),
                Path.Combine(winDir, "Web", "4K", "Wallpaper", "Windows", "img0_3840x2160.jpg")
            };
            return candidates.FirstOrDefault(File.Exists);
        }
        catch
        {
            return null;
        }
    }

    public static bool ApplyStaticFallback(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            return false;

        return SystemParametersInfo(
            SpiSetDeskWallpaper,
            0,
            Path.GetFullPath(imagePath),
            SpifUpdateIniFile | SpifSendChange);
    }
}
