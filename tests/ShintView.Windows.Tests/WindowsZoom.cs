using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ShintView.Windows.Tests;

/// <summary>Changes the zoom of the main screen like the Windows settings page does, and puts it back.</summary>
public sealed partial class WindowsZoom : IDisposable
{
    private const int OnlyActive = 2;
    private const int GetZoom = -3;
    private const int SetZoom = -4;
    private static readonly int[] Steps = [100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500];

    private readonly int _before;
    private readonly System.Drawing.Size _screen = WindowsDesk.ScreenSize();

    public WindowsZoom(int largest)
    {
        var sizes = WindowsDesk.ScreenSizes();
        foreach (var size in sizes.Where(size => size.Width > _screen.Width && size.Height > _screen.Height))
        {
            if (Largest >= largest)
            {
                break;
            }

            WindowsDesk.ChangeScreen(size.Width, size.Height);
            WindowsDesk.Until(() => Largest >= largest, seconds: 2);
        }

        Assert.True(Largest >= largest, $"Windows offers {Largest} % at most, with these screens: {string.Join(", ", sizes)}");
        _before = Current;
    }

    public static int Current
    {
        get
        {
            var zoom = Read();
            return Steps[zoom.Now - zoom.Smallest];
        }
    }

    public static int Largest
    {
        get
        {
            var zoom = Read();
            return Steps[zoom.Largest - zoom.Smallest];
        }
    }

    public static void Change(int percent)
    {
        var request = new Wanted { Place = MainScreen(SetZoom, Marshal.SizeOf<Wanted>()), Step = Array.IndexOf(Steps, percent) + Read().Smallest };
        Check(DisplayConfigSetDeviceInfo(ref request));
        Assert.True(WindowsDesk.Until(() => Current == percent), $"the zoom stays at {Current} %");
        Thread.Sleep(1500);
    }

    public static void SeeRealPixels() => Assert.NotEqual(0, SetThreadDpiAwarenessContext(-4));

    public void Dispose()
    {
        Change(_before);
        if (WindowsDesk.ScreenSize() != _screen)
        {
            WindowsDesk.ChangeScreen(_screen.Width, _screen.Height);
        }
    }

    private static Known Read()
    {
        var zoom = new Known { Place = MainScreen(GetZoom, Marshal.SizeOf<Known>()) };
        Check(DisplayConfigGetDeviceInfo(ref zoom));
        return zoom;
    }

    private static Header MainScreen(int kind, int size)
    {
        Check(GetDisplayConfigBufferSizes(OnlyActive, out var pathCount, out var modeCount));
        var paths = new Path[pathCount];
        var modes = new Mode[modeCount];
        Check(QueryDisplayConfig(OnlyActive, ref pathCount, paths, ref modeCount, modes, 0));
        return new Header { Kind = kind, Size = size, Adapter = paths[0].Adapter, Id = paths[0].Id };
    }

    private static void Check(int error)
    {
        if (error != 0)
        {
            throw new Win32Exception(error);
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int GetDisplayConfigBufferSizes(uint flags, out int paths, out int modes);

    [LibraryImport("user32.dll")]
    private static partial int QueryDisplayConfig(uint flags, ref int pathCount, [Out] Path[] paths, ref int modeCount, [Out] Mode[] modes, nint topology);

    [LibraryImport("user32.dll")]
    private static partial int DisplayConfigGetDeviceInfo(ref Known zoom);

    [LibraryImport("user32.dll")]
    private static partial int DisplayConfigSetDeviceInfo(ref Wanted zoom);

    [LibraryImport("user32.dll")]
    private static partial nint SetThreadDpiAwarenessContext(nint context);

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public int Kind;
        public int Size;
        public uint AdapterLow;
        public uint AdapterHigh;
        public uint Id;

        public ulong Adapter
        {
            set => (AdapterLow, AdapterHigh) = ((uint)value, (uint)(value >> 32));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Known
    {
        public Header Place;
        public int Smallest;
        public int Now;
        public int Largest;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Wanted
    {
        public Header Place;
        public int Step;
    }

    [StructLayout(LayoutKind.Explicit, Size = 72)]
    private struct Path
    {
        [FieldOffset(0)]
        public ulong Adapter;

        [FieldOffset(8)]
        public uint Id;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct Mode
    {
        [FieldOffset(0)]
        public int Kind;
    }
}
