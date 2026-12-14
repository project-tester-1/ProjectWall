using System.Runtime.InteropServices;

namespace ProjectWall.Renderer.Media;

internal static class WicImageHelper
{
    private static readonly Guid ClsidWicImagingFactory = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    private static readonly Guid GuidWicPixelFormat32bppBgra = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");
    private static readonly Guid GuidWicPixelFormat8bppGray = new("6fddc324-4e03-4bfe-b185-3d77768dc908");
    private static readonly Guid GuidContainerFormatPng = new("1b7cfaf4-713f-473c-bbcd-6137425faeaf");

    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const int WicDecodeMetadataCacheOnLoad = 1;
    private const int WicBitmapEncoderNoCache = 2;

    public static (byte[] BgraPixels, int Width, int Height) DecodeFirstFrameBgra32(string filePath)
    {
        var factory = CreateFactory();
        try
        {
            factory.CreateDecoderFromFilename(filePath, IntPtr.Zero, GenericRead, WicDecodeMetadataCacheOnLoad, out var decoder);
            try
            {
                decoder.GetFrame(0, out var frame);
                try
                {
                    return ConvertFrameToBytes(factory, frame, GuidWicPixelFormat32bppBgra, 4);
                }
                finally
                {
                    Marshal.ReleaseComObject(frame);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(decoder);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    public static (byte[] GrayPixels, int Width, int Height) DecodeFirstFrameGray8(string filePath)
    {
        var factory = CreateFactory();
        try
        {
            factory.CreateDecoderFromFilename(filePath, IntPtr.Zero, GenericRead, WicDecodeMetadataCacheOnLoad, out var decoder);
            try
            {
                decoder.GetFrame(0, out var frame);
                try
                {
                    return ConvertFrameToBytes(factory, frame, GuidWicPixelFormat8bppGray, 1);
                }
                finally
                {
                    Marshal.ReleaseComObject(frame);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(decoder);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    public static List<WicFrame> DecodeAllFramesBgra32(string filePath)
    {
        var frames = new List<WicFrame>();
        var factory = CreateFactory();
        try
        {
            factory.CreateDecoderFromFilename(filePath, IntPtr.Zero, GenericRead, WicDecodeMetadataCacheOnLoad, out var decoder);
            try
            {
                decoder.GetFrameCount(out var count);
                for (uint i = 0; i < count; i++)
                {
                    decoder.GetFrame(i, out var frame);
                    try
                    {
                        var (bgra, w, h) = ConvertFrameToBytes(factory, frame, GuidWicPixelFormat32bppBgra, 4);
                        var (left, top, delayMs, disposal) = ReadGifMetadata(frame);
                        frames.Add(new WicFrame(bgra, w, h, left, top, delayMs, disposal));
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(frame);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(decoder);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }

        return frames;
    }

    public static void SaveGray8Png(string filePath, byte[] grayBytes, int width, int height)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var factory = CreateFactory();
        try
        {
            factory.CreateStream(out var stream);
            try
            {
                stream.InitializeFromFilename(filePath, GenericWrite);
                var container = GuidContainerFormatPng;
                factory.CreateEncoder(ref container, IntPtr.Zero, out var encoder);
                try
                {
                    encoder.Initialize(stream, WicBitmapEncoderNoCache);
                    var bag = IntPtr.Zero;
                    encoder.CreateNewFrame(out var frameEncode, ref bag);
                    try
                    {
                        frameEncode.Initialize(bag);
                        frameEncode.SetSize((uint)width, (uint)height);
                        var pf = GuidWicPixelFormat8bppGray;
                        frameEncode.SetPixelFormat(ref pf);
                        frameEncode.WritePixels((uint)height, (uint)width, (uint)grayBytes.Length, grayBytes);
                        frameEncode.Commit();
                        encoder.Commit();
                    }
                    finally
                    {
                        if (bag != IntPtr.Zero)
                            Marshal.Release(bag);
                        Marshal.ReleaseComObject(frameEncode);
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(encoder);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(stream);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    private static (byte[] Bytes, int Width, int Height) ConvertFrameToBytes(
        IWICImagingFactory factory,
        IWICBitmapFrameDecode frame,
        Guid targetFormat,
        int bytesPerPixel)
    {
        factory.CreateFormatConverter(out var converter);
        try
        {
            converter.Initialize(frame, ref targetFormat, 0, IntPtr.Zero, 0.0, 0);
            converter.GetSize(out var w, out var h);
            var width = Math.Max(1, (int)w);
            var height = Math.Max(1, (int)h);
            var stride = (uint)(width * bytesPerPixel);
            var buffer = new byte[stride * height];
            converter.CopyPixels(IntPtr.Zero, stride, (uint)buffer.Length, buffer);
            return (buffer, width, height);
        }
        finally
        {
            Marshal.ReleaseComObject(converter);
        }
    }

    private static (int Left, int Top, int DelayMs, int Disposal) ReadGifMetadata(IWICBitmapFrameDecode frame)
    {
        var left = 0;
        var top = 0;
        var delayMs = 100;
        var disposal = 0;

        try
        {
            frame.GetMetadataQueryReader(out var reader);
            try
            {
                if (TryReadMetadataInt(reader, "/imgdesc/Left", out var l)) left = Math.Max(0, l);
                if (TryReadMetadataInt(reader, "/imgdesc/Top", out var t)) top = Math.Max(0, t);
                if (TryReadMetadataInt(reader, "/grctlext/Delay", out var d)) delayMs = Math.Max(20, d * 10);
                if (TryReadMetadataInt(reader, "/grctlext/Disposal", out var disp)) disposal = disp;
            }
            finally
            {
                Marshal.ReleaseComObject(reader);
            }
        }
        catch
        {
        }

        return (left, top, delayMs, disposal);
    }

    private static unsafe bool TryReadMetadataInt(IWICMetadataQueryReader reader, string query, out int value)
    {
        value = 0;
        PROPVARIANT pv = default;
        var hr = reader.GetMetadataByName(query, (IntPtr)(&pv));
        if (hr < 0)
            return false;

        try
        {
            switch (pv.vt)
            {
                case 2: // VT_I2
                    value = pv.iVal;
                    return true;
                case 3: // VT_I4
                    value = pv.lVal;
                    return true;
                case 17: // VT_UI1
                    value = pv.bVal;
                    return true;
                case 18: // VT_UI2
                    value = pv.uiVal;
                    return true;
                case 19: // VT_UI4
                    value = unchecked((int)pv.ulVal);
                    return true;
                default:
                    return false;
            }
        }
        finally
        {
            PropVariantClear((IntPtr)(&pv));
        }
    }

    private static IWICImagingFactory CreateFactory()
    {
        var type = Type.GetTypeFromCLSID(ClsidWicImagingFactory)
            ?? throw new InvalidOperationException("WIC Imaging Factory CLSID not available.");
        return (IWICImagingFactory)Activator.CreateInstance(type)!;
    }

    internal sealed record WicFrame(byte[] BgraPixels, int Width, int Height, int Left, int Top, int DelayMs, int Disposal);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(IntPtr pvar);

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public byte bVal;
        [FieldOffset(8)] public short iVal;
        [FieldOffset(8)] public ushort uiVal;
        [FieldOffset(8)] public int lVal;
        [FieldOffset(8)] public uint ulVal;
    }

    [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICImagingFactory
    {
        void CreateDecoderFromFilename([MarshalAs(UnmanagedType.LPWStr)] string wzFilename, IntPtr pguidVendor, uint dwDesiredAccess, int metadataOptions, out IWICBitmapDecoder ppIDecoder);
        void CreateDecoderFromStream(IntPtr pIStream, IntPtr pguidVendor, int metadataOptions, out IWICBitmapDecoder ppIDecoder);
        void CreateDecoderFromFileHandle(IntPtr hFile, IntPtr pguidVendor, int metadataOptions, out IWICBitmapDecoder ppIDecoder);
        void CreateComponentInfo(ref Guid clsidComponent, out IntPtr ppIInfo);
        void CreateDecoder(ref Guid guidContainerFormat, IntPtr pguidVendor, out IWICBitmapDecoder ppIDecoder);
        void CreateEncoder(ref Guid guidContainerFormat, IntPtr pguidVendor, out IWICBitmapEncoder ppIEncoder);
        void CreatePalette(out IntPtr ppIPalette);
        void CreateFormatConverter(out IWICFormatConverter ppIFormatConverter);
        void CreateBitmapScaler(out IntPtr ppIBitmapScaler);
        void CreateBitmapClipper(out IntPtr ppIBitmapClipper);
        void CreateBitmapFlipRotator(out IntPtr ppIBitmapFlipRotator);
        void CreateStream(out IWICStream ppIWICStream);
    }

    [ComImport, Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapDecoder
    {
        void QueryCapability(IntPtr pIStream, out uint pdwCapability);
        void Initialize(IntPtr pIStream, int cacheOptions);
        void GetContainerFormat(out Guid pguidContainerFormat);
        void GetDecoderInfo(out IntPtr ppIDecoderInfo);
        void CopyPalette(IntPtr pIPalette);
        void GetMetadataQueryReader(out IWICMetadataQueryReader ppIMetadataQueryReader);
        void GetPreview(out IntPtr ppIBitmapSource);
        void GetColorContexts(uint cCount, IntPtr ppIColorContexts, out uint pcActualCount);
        void GetThumbnail(out IntPtr ppIThumbnail);
        void GetFrameCount(out uint pCount);
        void GetFrame(uint index, out IWICBitmapFrameDecode ppIBitmapFrame);
    }

    [ComImport, Guid("3b16811b-6a43-4ec9-a813-3d930c13b940"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapFrameDecode
    {
        void GetSize(out uint puiWidth, out uint puiHeight);
        void GetPixelFormat(out Guid pPixelFormat);
        void GetResolution(out double pDpiX, out double pDpiY);
        void CopyPalette(IntPtr pIPalette);
        void CopyPixels(IntPtr prc, uint cbStride, uint cbBufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] pbBuffer);
        void GetMetadataQueryReader(out IWICMetadataQueryReader ppIMetadataQueryReader);
    }

    [ComImport, Guid("00000301-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICFormatConverter
    {
        void GetSize(out uint puiWidth, out uint puiHeight);
        void GetPixelFormat(out Guid pPixelFormat);
        void GetResolution(out double pDpiX, out double pDpiY);
        void CopyPalette(IntPtr pIPalette);
        void CopyPixels(IntPtr prc, uint cbStride, uint cbBufferSize, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] pbBuffer);
        void Initialize(IWICBitmapFrameDecode pISource, ref Guid dstFormat, int dither, IntPtr pIPalette, double alphaThresholdPercent, int paletteTranslate);
    }

    [ComImport, Guid("30989668-e1c9-4597-b395-458eedb808df"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICMetadataQueryReader
    {
        void GetContainerFormat(out Guid pguidContainerFormat);
        void GetLocation(uint cchMaxLength, IntPtr wzNamespace, out uint pcchActualLength);
        [PreserveSig]
        int GetMetadataByName([MarshalAs(UnmanagedType.LPWStr)] string wzName, IntPtr pvarValue);
    }

    [ComImport, Guid("135ff860-22b7-4ddf-b0f6-218f4f299a43"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICStream
    {
        void Read(IntPtr pv, uint cb, IntPtr pcbRead);
        void Write(IntPtr pv, uint cb, IntPtr pcbWritten);
        void Seek(long dlibMove, uint dwOrigin, IntPtr plibNewPosition);
        void SetSize(ulong libNewSize);
        void CopyTo(IntPtr pstm, ulong cb, IntPtr pcbRead, IntPtr pcbWritten);
        void Commit(uint grfCommitFlags);
        void Revert();
        void LockRegion(ulong libOffset, ulong cb, uint dwLockType);
        void UnlockRegion(ulong libOffset, ulong cb, uint dwLockType);
        void Stat(IntPtr pstatstg, uint grfStatFlag);
        void Clone(out IntPtr ppstm);
        void InitializeFromIStream(IntPtr pIStream);
        void InitializeFromFilename([MarshalAs(UnmanagedType.LPWStr)] string wzFileName, uint dwDesiredAccess);
    }

    [ComImport, Guid("00000103-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapEncoder
    {
        void Initialize(IWICStream pIStream, int cacheOption);
        void GetContainerFormat(out Guid pguidContainerFormat);
        void GetEncoderInfo(out IntPtr ppIEncoderInfo);
        void SetColorContexts(uint cCount, IntPtr ppIColorContext);
        void SetPalette(IntPtr pIPalette);
        void SetThumbnail(IntPtr pIThumbnail);
        void SetPreview(IntPtr pIPreview);
        void CreateNewFrame(out IWICBitmapFrameEncode ppIFrameEncode, ref IntPtr ppIEncoderOptions);
        void Commit();
    }

    [ComImport, Guid("00000105-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IWICBitmapFrameEncode
    {
        void Initialize(IntPtr pIEncoderOptions);
        void SetSize(uint uiWidth, uint uiHeight);
        void SetResolution(double dpiX, double dpiY);
        void SetPixelFormat(ref Guid pPixelFormat);
        void SetColorContexts(uint cCount, IntPtr ppIColorContext);
        void SetPalette(IntPtr pIPalette);
        void SetThumbnail(IntPtr pIThumbnail);
        void WritePixels(uint lineCount, uint cbStride, uint cbBufferSize, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] byte[] pbPixels);
        void WriteSource(IntPtr pIBitmapSource, IntPtr prc);
        void Commit();
    }
}
