using System.Runtime.InteropServices;
using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Desktop;

public static class DesktopWallpaperCom
{
    private static readonly Guid ClsidDesktopWallpaper = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");

    public static bool SetStaticWallpaperForMonitor(
        int monitorIndex,
        string imagePath,
        WallpaperFitMode fitMode = WallpaperFitMode.Fill)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            return false;

        var fullPath = Path.GetFullPath(imagePath);
        object? instance = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidDesktopWallpaper);
            if (type is null)
                return DesktopFallback.ApplyStaticFallback(fullPath);

            instance = Activator.CreateInstance(type);
            if (instance is not IDesktopWallpaper wallpaper)
                return DesktopFallback.ApplyStaticFallback(fullPath);

            var position = fitMode switch
            {
                WallpaperFitMode.Center => DesktopWallpaperPosition.Center,
                WallpaperFitMode.Stretch => DesktopWallpaperPosition.Stretch,
                WallpaperFitMode.Fit => DesktopWallpaperPosition.Fit,
                WallpaperFitMode.Span => DesktopWallpaperPosition.Span,
                _ => DesktopWallpaperPosition.Fill
            };
            wallpaper.SetPosition(position);

            var count = wallpaper.GetMonitorDevicePathCount();
            if (monitorIndex < 0 || monitorIndex >= count)
            {
                for (uint i = 0; i < count; i++)
                {
                    var id = wallpaper.GetMonitorDevicePathAt(i);
                    wallpaper.SetWallpaper(id, fullPath);
                }
            }
            else
            {
                var id = wallpaper.GetMonitorDevicePathAt((uint)monitorIndex);
                wallpaper.SetWallpaper(id, fullPath);
            }

            return true;
        }
        catch
        {
            return DesktopFallback.ApplyStaticFallback(fullPath);
        }
        finally
        {
            if (instance is not null && Marshal.IsComObject(instance))
                Marshal.ReleaseComObject(instance);
        }
    }

    private enum DesktopWallpaperPosition
    {
        Center = 0,
        Tile = 1,
        Stretch = 2,
        Fit = 3,
        Fill = 4,
        Span = 5
    }

    [ComImport]
    [Guid("B92B56A9-8B55-414F-9A8A-5A3E9BAA807E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint monitorIndex);
        uint GetMonitorDevicePathCount();
        void GetMonitorRect([MarshalAs(UnmanagedType.LPWStr)] string monitorID, out RECT displayRect);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(DesktopWallpaperPosition position);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
