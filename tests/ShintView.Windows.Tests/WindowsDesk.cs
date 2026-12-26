using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ShintView.Windows.Tests;

public static partial class WindowsDesk
{
    public static nint WaitForWidget()
    {
        Assert.True(Until(() => FindWindow(null, "ShintView widget") is var found && found != 0 && IsWindowVisible(found)));
        return FindWindow(null, "ShintView widget");
    }

    public static bool Until(Func<bool> condition, int seconds = 10)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalSeconds < seconds)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(100);
        }

        return false;
    }

    public static void AssertInCorner(nint widget) =>
        Assert.True(Until(() => IsInCorner(widget)), $"{AreaOf(widget)} in {WorkingArea()}");

    public static bool IsInCorner(nint widget)
    {
        var (area, screen) = (AreaOf(widget), WorkingArea());
        return Math.Abs(screen.Right - area.Right - 16) <= 1 && Math.Abs(area.Top - screen.Top - 16) <= 1;
    }

    public static int ColorsIn(Rectangle area)
    {
        using var image = FlaUI.Core.Capturing.Capture.Rectangle(area);
        var colors = new HashSet<int>();
        for (var y = 0; y < image.Bitmap.Height; y++)
        {
            for (var x = 0; x < image.Bitmap.Width; x++)
            {
                colors.Add(image.Bitmap.GetPixel(x, y).ToArgb());
            }
        }

        return colors.Count;
    }

    public static Rectangle AreaOf(nint window)
    {
        Assert.True(GetWindowRect(window, out var area));
        return Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom);
    }

    public static Point CenterOf(nint window)
    {
        var area = AreaOf(window);
        return new Point(area.X + (area.Width / 2), area.Y + (area.Height / 2));
    }

    public static Rectangle WorkingArea()
    {
        Assert.True(SystemParametersInfo(0x30, 0, out var area, 0));
        return Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom);
    }

    public static Size ScreenSize() => new(GetSystemMetrics(0), GetSystemMetrics(1));

    public static Size[] ScreenSizes() => [.. ScreenModes().Select(SizeOf).Distinct().OrderBy(size => size.Width * size.Height)];

    public static void ChangeScreen(int width, int height)
    {
        var mode = ScreenModes().Last(mode => SizeOf(mode) == new Size(width, height));
        Assert.Equal(0, ChangeDisplaySettings(mode, 0));
        Assert.True(Until(() => ScreenSize() == new Size(width, height)), $"the screen stays at {ScreenSize()}");
    }

    private static List<byte[]> ScreenModes()
    {
        const int Length = 220;
        const int LengthPlace = 68;
        var modes = new List<byte[]>();
        while (true)
        {
            var mode = new byte[Length];
            BitConverter.TryWriteBytes(mode.AsSpan(LengthPlace), (ushort)Length);
            if (!EnumDisplaySettings(null, modes.Count, mode))
            {
                return modes;
            }

            modes.Add(mode);
        }
    }

    private static Size SizeOf(byte[] mode) => new(BitConverter.ToInt32(mode, 172), BitConverter.ToInt32(mode, 176));

    [LibraryImport("user32.dll", EntryPoint = "EnumDisplaySettingsW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplaySettings(string? screen, int index, [In, Out] byte[] mode);

    [LibraryImport("user32.dll", EntryPoint = "ChangeDisplaySettingsW")]
    private static partial int ChangeDisplaySettings([In] byte[] mode, uint options);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint FindWindow(string? kind, string? title);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Edges area);

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint parameter, out Edges area, uint update);

    [StructLayout(LayoutKind.Sequential)]
    public struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
