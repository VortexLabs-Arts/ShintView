using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ShintView.Windows.Desktop;

public static class DesktopWindow
{
    private const WINDOW_EX_STYLE Quiet = WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW;
    private const nint LastPlace = 1;
    private const WINDOW_EX_STYLE ClickThrough = WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT;

    public static void NeverTakeFocus(nint window, bool passesClicks)
    {
        var handle = new HWND(window);
        var current = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var wanted = (current | Quiet) & ~WINDOW_EX_STYLE.WS_EX_APPWINDOW;
        wanted = passesClicks ? wanted | ClickThrough : wanted & ~WINDOW_EX_STYLE.WS_EX_TRANSPARENT;
        if (wanted == current)
        {
            return;
        }

        _ = PInvoke.SetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)wanted);
        if (passesClicks && !current.HasFlag(WINDOW_EX_STYLE.WS_EX_LAYERED))
        {
            // A layered window stays invisible until its opacity is given.
            PInvoke.SetLayeredWindowAttributes(handle, default, 255, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        }
    }

    public static void PutAboveEverything(nint window) => Place(window, HWND.HWND_TOPMOST);

    // Windows sometimes refuses to give the keyboard to a window, and then leaves it behind the others.
    public static void ShowAboveOthers(nint window)
    {
        if (PInvoke.GetForegroundWindow() != new HWND(window))
        {
            Place(window, HWND.HWND_TOPMOST);
            Place(window, HWND.HWND_NOTOPMOST);
        }
    }

    /// <summary>Whether another program is above this window, or null while Windows changes screens.</summary>
    public static unsafe bool? IsPassedByAnother(nint window)
    {
        var front = PInvoke.GetForegroundWindow();
        uint process = 0;
        if (front.IsNull || PInvoke.GetWindowThreadProcessId(front, &process) == 0)
        {
            return null;
        }

        var above = new HWND(window);
        while (process != Environment.ProcessId && !above.IsNull && above != front)
        {
            above = PInvoke.GetWindow(above, GET_WINDOW_CMD.GW_HWNDPREV);
        }

        return process != Environment.ProcessId && above == front;
    }

    public static unsafe bool IsInUse
    {
        get
        {
            uint process = 0;
            _ = PInvoke.GetWindowThreadProcessId(PInvoke.GetForegroundWindow(), &process);
            return process == Environment.ProcessId;
        }
    }

    /// <summary>The window of another program that Windows holds for the one in use, and where the mouse is over it.</summary>
    public static unsafe (nint Window, int X, int Y)? PointedInUse
    {
        get
        {
            var front = PInvoke.GetForegroundWindow();
            uint process = 0;
            return !front.IsNull
                && PInvoke.GetWindowThreadProcessId(front, &process) != 0
                && process != Environment.ProcessId
                && PInvoke.GetCursorPos(out var mouse)
                && PInvoke.GetAncestor(PInvoke.WindowFromPoint(mouse), GET_ANCESTOR_FLAGS.GA_ROOT) == front
                ? ((nint)front, mouse.X, mouse.Y)
                : null;
        }
    }

    // Windows refuses a place next to the window of a program that runs as administrator, but always allows the last one.
    public static void PutBehind(nint window, nint other)
    {
        if (!Place(window, new HWND(other)))
        {
            Place(window, new HWND(LastPlace));
        }
    }

    public static TimeSpan SinceLastInput
    {
        get
        {
            var last = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            return PInvoke.GetLastInputInfo(ref last)
                ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - last.dwTime))
                : TimeSpan.Zero;
        }
    }

    private static bool Place(nint window, HWND after) => PInvoke.SetWindowPos(
        new HWND(window),
        after,
        0,
        0,
        0,
        0,
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

    public static unsafe bool IsScreenTaken(nint window)
    {
        var front = PInvoke.GetForegroundWindow();
        if (front.IsNull || front == PInvoke.GetShellWindow() || IsDesktop(front) || HasTitleBar(front))
        {
            return false;
        }

        uint process;
        _ = PInvoke.GetWindowThreadProcessId(front, &process);
        var screen = PInvoke.MonitorFromWindow(front, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var here = PInvoke.MonitorFromWindow(new HWND(window), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var details = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        return process != Environment.ProcessId
            && screen == here
            && PInvoke.GetMonitorInfo(screen, ref details)
            && PInvoke.GetWindowRect(front, out var area)
            && area.left <= details.rcMonitor.left
            && area.top <= details.rcMonitor.top
            && area.right >= details.rcMonitor.right
            && area.bottom >= details.rcMonitor.bottom;
    }

    private static bool HasTitleBar(HWND window) =>
        ((WINDOW_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_STYLE)).HasFlag(WINDOW_STYLE.WS_CAPTION);

    private static bool IsDesktop(HWND window)
    {
        Span<char> name = stackalloc char[64];
        var length = PInvoke.GetClassName(window, name);
        return name[..length] is "WorkerW" or "Progman";
    }
}
