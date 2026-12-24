using System.Runtime.InteropServices;
using KeyDeck;

namespace KeyDeck.Platform;

internal sealed record IconPixels(byte[] Rgba, int Width, int Height);

internal static unsafe class AppIconExtractor
{
    const uint BiRgb = 0;
    const int MaxIconSize = 256;

    public static IconPixels? TryExtract(string? path)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(path)) return null;
        if (!File.Exists(path) && !Directory.Exists(path)) return null;

        var info = new NativeMethods.SHFILEINFOW();
        uint size = (uint)sizeof(NativeMethods.SHFILEINFOW);
        nint result = NativeMethods.SHGetFileInfo(path, 0, ref info, size, NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_LARGEICON);
        if (result == 0 || info.hIcon == 0) return null;

        try
        {
            return FromIcon(info.hIcon);
        }
        finally
        {
            NativeMethods.DestroyIcon(info.hIcon);
        }
    }

    static IconPixels? FromIcon(nint hIcon)
    {
        if (!NativeMethods.GetIconInfo(hIcon, out NativeMethods.ICONINFO iconInfo)) return null;

        try
        {
            if (iconInfo.hbmColor == 0) return null;

            int bitmapSize = sizeof(NativeMethods.BITMAP);
            if (NativeMethods.GetObject(iconInfo.hbmColor, bitmapSize, out NativeMethods.BITMAP bitmap) == 0)
                return null;

            int width = bitmap.bmWidth;
            int height = Math.Abs(bitmap.bmHeight);
            if (width <= 0 || height <= 0 || width > MaxIconSize || height > MaxIconSize)
                return null;

            var header = new NativeMethods.BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(NativeMethods.BITMAPINFOHEADER),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = BiRgb,
            };

            byte[] bgra = new byte[width * height * 4];
            nint hdc = NativeMethods.GetDC(0);
            if (hdc == 0) return null;

            int lines;
            try
            {
                fixed (byte* pixels = bgra)
                {
                    lines = NativeMethods.GetDIBits(hdc, iconInfo.hbmColor, 0, (uint)height, pixels, ref header, 0);
                }
            }
            finally
            {
                NativeMethods.ReleaseDC(0, hdc);
            }

            if (lines == 0) return null;

            byte[] rgba = new byte[bgra.Length];
            bool hasAlpha = false;
            for (int i = 0; i + 3 < bgra.Length; i += 4)
            {
                if (bgra[i + 3] != 0)
                {
                    hasAlpha = true;
                    break;
                }
            }

            for (int i = 0; i + 3 < bgra.Length; i += 4)
            {
                rgba[i] = bgra[i + 2];
                rgba[i + 1] = bgra[i + 1];
                rgba[i + 2] = bgra[i];
                rgba[i + 3] = hasAlpha ? bgra[i + 3] : (byte)255;
            }

            return new IconPixels(rgba, width, height);
        }
        finally
        {
            if (iconInfo.hbmMask != 0) NativeMethods.DeleteObject(iconInfo.hbmMask);
            if (iconInfo.hbmColor != 0) NativeMethods.DeleteObject(iconInfo.hbmColor);
        }
    }
}
