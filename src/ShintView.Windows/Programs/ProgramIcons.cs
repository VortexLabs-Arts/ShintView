using System.Globalization;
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

        var icon = Find(programId);
        if (icon.IsNull)
        {
            return null;
        }

        try
        {
            return Read(icon);
        }
        finally
        {
            PInvoke.DestroyIcon(icon);
        }
    }

    // A file with several icons is followed by the number of the one to show: "app.dll,3".
    // Windows Installer keeps icons in files without an extension, that Explorer would show as a blank page.
    private static unsafe HICON Find(string place)
    {
        var comma = place.LastIndexOf(',');
        var number = 0;
        var isNumbered = comma > 0 && int.TryParse(
            place.AsSpan(comma + 1), NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture, out number);
        if (isNumbered)
        {
            place = place[..comma];
        }

        if (isNumbered || !Path.HasExtension(place))
        {
            HICON chosen;
            fixed (char* file = place)
            {
                if (PInvoke.ExtractIconEx(file, number, &chosen, null, 1) == 1 && !chosen.IsNull)
                {
                    return chosen;
                }
            }
        }

        SHFILEINFOW info = default;
        PInvoke.SHGetFileInfo(place, default(FILE_FLAGS_AND_ATTRIBUTES), ref info, SHGFI_FLAGS.SHGFI_ICON | SHGFI_FLAGS.SHGFI_LARGEICON);
        return info.hIcon;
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
