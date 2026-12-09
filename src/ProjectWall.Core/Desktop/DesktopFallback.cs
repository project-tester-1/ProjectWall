using System.Runtime.InteropServices;

namespace ProjectWall.Core.Desktop;

public static partial class DesktopFallback
{
    private const uint SpiSetDeskWallpaper = 0x0014;
    private const uint SpifUpdateIniFile = 0x01;
    private const uint SpifSendChange = 0x02;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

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
