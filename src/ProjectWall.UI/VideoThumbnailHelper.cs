using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace ProjectWall.UI;

internal static class VideoThumbnailHelper
{
    private static readonly Guid ShellItem2Guid = new("7e9fb0d3-919f-4307-ab2e-9b1860310c93");
    private static readonly Guid ImageFactoryGuid = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
    private static readonly Guid PropKeyFormatId = new("64440491-4c8b-11d1-8b70-080036b11a03");

    public static BitmapImage? GetOrCreateThumbnail(string videoPath, string thumbnailsDir, string id)
    {
        try
        {
            Directory.CreateDirectory(thumbnailsDir);
            var cachedPath = Path.Combine(thumbnailsDir, $"{id}.png");
            if (File.Exists(cachedPath))
                return LoadFrozenImage(cachedPath);

            if (!File.Exists(videoPath))
                return null;

            if (SHCreateItemFromParsingName(videoPath, IntPtr.Zero, ImageFactoryGuid, out var rawFactory) != 0 || rawFactory is null)
                return null;

            var factory = (IShellItemImageFactory)rawFactory;
            try
            {
                var hr = factory.GetImage(new SIZE(320, 180), SiigbfThumbnailOnly | SiigbfBiggerSizeOk, out var hBitmap);
                if (hr != 0 || hBitmap == IntPtr.Zero)
                    return null;

                try
                {
                    var source = Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());

                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(source));
                    using (var fs = new FileStream(cachedPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        encoder.Save(fs);
                    }

                    return LoadFrozenImage(cachedPath);
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
            finally
            {
                if (Marshal.IsComObject(factory))
                    Marshal.ReleaseComObject(factory);
            }
        }
        catch
        {
            return null;
        }
    }

    public static (int Width, int Height) TryGetVideoDimensions(string videoPath)
    {
        try
        {
            if (SHCreateItemFromParsingName(videoPath, IntPtr.Zero, ShellItem2Guid, out var rawItem) != 0 || rawItem is null)
                return (0, 0);

            var item = (IShellItem2)rawItem;
            try
            {
                var widthKey = new PROPERTYKEY { fmtid = PropKeyFormatId, pid = 3 };
                var heightKey = new PROPERTYKEY { fmtid = PropKeyFormatId, pid = 4 };
                item.GetUInt32(ref widthKey, out var w);
                item.GetUInt32(ref heightKey, out var h);
                return ((int)w, (int)h);
            }
            finally
            {
                if (Marshal.IsComObject(item))
                    Marshal.ReleaseComObject(item);
            }
        }
        catch
        {
            return (0, 0);
        }
    }

    private static BitmapImage? LoadFrozenImage(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.DecodePixelWidth = 240;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private const int SiigbfBiggerSizeOk = 0x01;
    private const int SiigbfThumbnailOnly = 0x08;

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE(int cx, int cy)
    {
        public int cx = cx;
        public int cy = cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    [ComImport]
    [Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem2
    {
        void BindToHandler();
        void GetParent();
        void GetDisplayName();
        void GetAttributes();
        void Compare();
        void GetPropertyStore();
        void GetPropertyStoreWithCreateObject();
        void GetPropertyStoreForKeys();
        void GetPropertyDescriptionList();
        void Update();
        void GetProperty();
        void GetCLSID();
        void GetFileTime();
        void GetInt32();
        void GetString();
        void GetUInt32(ref PROPERTYKEY key, out uint pui);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out object? ppv);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);
}
