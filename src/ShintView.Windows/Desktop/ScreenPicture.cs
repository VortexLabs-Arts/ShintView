using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace ShintView.Windows.Desktop;

/// <summary>What a screen shows right now. It only ever stays in memory.</summary>
public static class ScreenPicture
{
    public static unsafe byte[]? Take(int x, int y, int width, int height)
    {
        // Windows draws at its own pace: a window just hidden would still be in the picture.
        PInvoke.DwmFlush();
        PInvoke.DwmFlush();
        var screen = PInvoke.GetDC(HWND.Null);
        var copy = PInvoke.CreateCompatibleDC(screen);
        var bitmap = PInvoke.CreateCompatibleBitmap(screen, width, height);
        var before = PInvoke.SelectObject(copy, bitmap);
        try
        {
            var isCopied = PInvoke.BitBlt(copy, 0, 0, width, height, screen, x, y, ROP_CODE.SRCCOPY | ROP_CODE.CAPTUREBLT);
            PInvoke.SelectObject(copy, before);
            var header = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = 32,
                },
            };
            var pixels = new byte[width * height * 4];
            fixed (byte* start = pixels)
            {
                return isCopied && PInvoke.GetDIBits(screen, bitmap, 0, (uint)height, start, &header, DIB_USAGE.DIB_RGB_COLORS) == height
                    ? pixels
                    : null;
            }
        }
        finally
        {
            PInvoke.DeleteDC(copy);
            PInvoke.DeleteObject(bitmap);
            _ = PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }
}
