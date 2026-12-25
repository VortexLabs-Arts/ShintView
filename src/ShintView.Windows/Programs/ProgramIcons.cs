using System.Runtime.InteropServices;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ShintView.Windows.Programs;

public sealed class ProgramIcons : IProgramIcons
{
    public IconPixels? Load(string programId)
    {
        if (!Path.IsPathFullyQualified(programId))
        {
            return null;
        }

        SHFILEINFOW info = default;
        PInvoke.SHGetFileInfo(programId, default(FILE_FLAGS_AND_ATTRIBUTES), ref info, SHGFI_FLAGS.SHGFI_ICON | SHGFI_FLAGS.SHGFI_LARGEICON);
        if (info.hIcon.IsNull)
        {
            return null;
        }

        try
        {
            return Read(info.hIcon);
        }
        finally
        {
            PInvoke.DestroyIcon(info.hIcon);
        }
    }

    private static unsafe IconPixels? Read(HICON icon)
    {
        ICONINFO parts;
        if (!PInvoke.GetIconInfo(icon, &parts))
        {
            return null;
        }

        var screen = PInvoke.GetDC(HWND.Null);
        try
        {
            var header = new BITMAPINFO();
            header.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
            if (parts.hbmColor.IsNull
                || PInvoke.GetDIBits(screen, parts.hbmColor, 0, 0, null, &header, DIB_USAGE.DIB_RGB_COLORS) == 0)
            {
                return null;
            }

            var width = header.bmiHeader.biWidth;
            var height = Math.Abs(header.bmiHeader.biHeight);
            header.bmiHeader.biHeight = -height;
            header.bmiHeader.biBitCount = 32;
            header.bmiHeader.biCompression = 0;
            var pixels = new byte[width * height * 4];
            fixed (byte* start = pixels)
            {
                if (PInvoke.GetDIBits(screen, parts.hbmColor, 0, (uint)height, start, &header, DIB_USAGE.DIB_RGB_COLORS) == 0)
                {
                    return null;
                }
            }

            MakeVisible(pixels);
            return new IconPixels(width, height, pixels);
        }
        finally
        {
            _ = PInvoke.ReleaseDC(HWND.Null, screen);
            PInvoke.DeleteObject((HGDIOBJ)parts.hbmColor.Value);
            PInvoke.DeleteObject((HGDIOBJ)parts.hbmMask.Value);
        }
    }

    // Old icons have no transparency channel: every pixel would be invisible.
    private static void MakeVisible(byte[] pixels)
    {
        for (var index = 3; index < pixels.Length; index += 4)
        {
            if (pixels[index] != 0)
            {
                return;
            }
        }

        for (var index = 3; index < pixels.Length; index += 4)
        {
            pixels[index] = byte.MaxValue;
        }
    }
}
