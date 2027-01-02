using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;
using static ShintView.Windows.Tests.WindowsDesk;

namespace ShintView.Windows.Tests;

public sealed partial class WidgetTests(ITestOutputHelper output)
{
    private const string Placing = "Place the widget with the mouse";
    private const int NoActivate = 0x08000000;
    private const int Transparent = 0x20;
    private const uint PowerBroadcast = 0x0218;
    private const nint BackFromSleep = 0x12;

    private static readonly AppSettings Ready = new() { HasFinishedWelcome = true };
    private static readonly AppSettings InGames = Ready with { WidgetPlace = new WidgetPlace { StaysOnTop = true, PassesClicks = true } };

    [Fact]
    public void TheWidgetWaitsInItsCornerAndOpensShintView()
    {
        using var app = Start(Ready);
        var widget = WaitForWidget();
        Thread.Sleep(3000);
        RunningApp.Capture("6 widget sur le bureau");
        AssertInCorner(widget);
        Assert.True((GetWindowLong(widget, -20) & NoActivate) != 0);
        Mouse.Click(CenterOf(widget));
        app.Find("What uses your PC the most");
        app.Quit();
    }

    [Theory]
    [InlineData(WidgetModel.Mini)]
    [InlineData(WidgetModel.Complete)]
    [InlineData(WidgetModel.Numbers)]
    public void EveryModelIsDrawnOnTheDesktop(WidgetModel model)
    {
        using var app = Start(Ready with { Widget = WidgetStyle.Default with { Model = model } });
        AssertInCorner(WaitForWidget());
        Thread.Sleep(3000);
        RunningApp.Capture($"6 widget {model}");
        app.Quit();
    }

    [Fact]
    public void TheWidgetIsDraggedWithoutTakingTheFocusAndStaysThere()
    {
        using var other = new TestProgram("window");
        other.WaitForWindow();
        SetForegroundWindow(other.Process.MainWindowHandle);
        Rectangle moved;
        using (var app = Start(Ready))
        {
            var widget = WaitForWidget();
            Thread.Sleep(1500);
            var front = GetForegroundWindow();
            var before = AreaOf(widget);
            Mouse.Position = CenterOf(widget);
            Mouse.Down(MouseButton.Left);
            Mouse.MoveBy(-340, 260);
            Thread.Sleep(200);
            Mouse.Up(MouseButton.Left);
            Thread.Sleep(1500);
            moved = AreaOf(widget);
            output.WriteLine($"From {before} to {moved}");
            Assert.InRange(moved.X - before.X, -345, -335);
            Assert.InRange(moved.Y - before.Y, 255, 265);
            Assert.Equal(front, GetForegroundWindow());
            app.Quit();
        }

        using var again = new RunningApp(isFirstLaunch: false, arguments: "--background");
        var back = WaitForWidget();
        Thread.Sleep(1500);
        Assert.Equal(moved.Location, AreaOf(back).Location);
        again.Quit();
    }

    [Fact]
    public void TheWidgetHidesWhenAnotherProgramTakesTheWholeScreen()
    {
        using var app = Start(Ready);
        var widget = WaitForWidget();
        using (var game = StartFullScreen())
        {
            Assert.True(Until(() => !IsWindowVisible(widget)));
            RunningApp.Capture("7 plein ecran sans l'option");
        }

        Assert.True(Until(() => IsWindowVisible(widget)));
        app.Quit();
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("topmost")]
    public void WithTheOptionTheWidgetStaysAboveAFullScreenWindowAndLetsClicksThrough(string kind)
    {
        using var app = Start(InGames);
        var widget = WaitForWidget();
        using var game = StartFullScreen(kind);
        var front = game.Process.MainWindowHandle;
        for (var second = 0; second < 6; second++)
        {
            Thread.Sleep(1000);
            Assert.True(IsWindowVisible(widget));
            Assert.Equal(front, GetForegroundWindow());
        }

        Assert.True(IsAbove(widget, front));
        Assert.True((GetWindowLong(widget, -20) & Transparent) != 0);
        Assert.True(ColorsIn(AreaOf(widget)) > 20, "the widget is not drawn");
        RunningApp.Capture($"8 plein ecran avec l'option {kind}");

        var clicks = ClicksOf(game);
        Mouse.Click(CenterOf(widget));
        Assert.True(Until(() => ClicksOf(game) == clicks + 1), $"{clicks} clicks before, {ClicksOf(game)} after");
        Assert.Equal(front, GetForegroundWindow());
        Assert.False(app.HasWindow);
    }

    [Fact]
    public void TheTrayIconAlwaysUnlocksPlacesAndHidesTheWidget()
    {
        using var app = Start(InGames);
        var widget = WaitForWidget();

        // The window exists a moment before it is at its place.
        var before = AreaOf(widget);
        Assert.True(Until(() =>
        {
            var previous = before;
            Thread.Sleep(500);
            before = AreaOf(widget);
            return before == previous;
        }));
        var center = CenterOf(widget);
        app.ChooseInTray(Placing);
        Assert.True(Until(() => FindWindow(null, Placing) != 0 && FindWindow(null, "ShintView widget") == 0));
        Thread.Sleep(1000);
        Mouse.Position = center;
        Mouse.Down(MouseButton.Left);
        Mouse.MoveBy(-200, 200);
        Thread.Sleep(200);
        Mouse.Up(MouseButton.Left);
        RunningApp.Capture("9 placer a la souris");
        Keyboard.Type(VirtualKeyShort.ENTER);
        Assert.True(Until(() => FindWindow(null, Placing) == 0));
        widget = WaitForWidget();
        Assert.True(Until(() => Near(AreaOf(widget).Location, before.X - 200, before.Y + 200)), $"{before} then {AreaOf(widget)}");
        Assert.True(Until(() => (GetWindowLong(widget, -20) & Transparent) != 0));

        app.ChooseInTray(Placing);
        Assert.True(Until(() => FindWindow(null, Placing) != 0));
        Thread.Sleep(1000);
        Keyboard.Type(VirtualKeyShort.LEFT);
        Keyboard.Type(VirtualKeyShort.ESCAPE);
        widget = WaitForWidget();
        Assert.True(Until(() => Near(AreaOf(widget).Location, before.X - 200, before.Y + 200)), $"after Escape: {AreaOf(widget)}");

        app.ChooseInTray("Let clicks through the widget");
        Assert.True(Until(() => (GetWindowLong(widget, -20) & Transparent) == 0));
        app.ChooseInTray("Hide the widget until I show it again");
        Assert.True(Until(() => FindWindow(null, "ShintView widget") == 0));
        app.ChooseInTray("Show the widget again");
        widget = WaitForWidget();
        Assert.True(Until(() => Near(AreaOf(widget).Location, before.X - 200, before.Y + 200)), $"shown again: {AreaOf(widget)}");
        app.Quit();
    }

    [Fact]
    public void TheWidgetComesBackAfterSleepAScreenChangeAndAnExplorerRestart()
    {
        using var app = Start(InGames);
        var widget = WaitForWidget();
        Thread.Sleep(1500);
        Assert.True(HasTrayIcon());

        SetWindowPos(widget, 0, 10, 10, 0, 0, 0x0001 | 0x0004 | 0x0010);
        PostMessage(RunningApp.TrayWindow, PowerBroadcast, BackFromSleep, 0);
        Assert.True(Until(() => IsInCorner(widget)), $"after sleep: {AreaOf(widget)}");

        var usual = ScreenSize();
        ChangeScreen(1280, 720);
        try
        {
            Assert.True(Until(() => IsInCorner(widget)), $"smaller screen: {AreaOf(widget)} in {WorkingArea()}");
            RunningApp.Capture("9 widget apres changement d'ecran");
        }
        finally
        {
            ChangeScreen(usual.Width, usual.Height);
        }

        Assert.True(Until(() => IsInCorner(widget)), $"usual screen: {AreaOf(widget)}");

        foreach (var explorer in Process.GetProcessesByName("explorer"))
        {
            explorer.Kill();
            explorer.WaitForExit();
            explorer.Dispose();
        }

        if (!Until(() => FindWindow("Shell_TrayWnd", null) != 0))
        {
            Process.Start("explorer.exe").Dispose();
        }

        Assert.True(Until(HasTrayIcon, seconds: 40), "the icon near the clock did not come back");
        Assert.True(Until(() => IsWindowVisible(widget) && IsInCorner(widget)), $"after Explorer: {AreaOf(widget)}");
        Thread.Sleep(3000);
        RunningApp.Capture("9 widget apres redemarrage de l'explorateur");
        app.Quit();
    }

    [Fact]
    public void ACriticalAlertColorsTheWidgetAndNotifies()
    {
        MeasureThresholds[] low =
        [
            .. MeasureThresholds.Defaults.Select(value => value.Measure != Measure.Memory ? value : value with
            {
                Watch = value.Watch! with { Percent = 1 },
                High = value.High! with { Percent = 2 },
                Critical = value.Critical! with { Percent = 3 },
            }),
        ];
        using var app = Start(Ready with { Thresholds = low });
        WaitForWidget();
        Thread.Sleep(36_000);
        RunningApp.Capture("10 alerte critique");
        Keyboard.TypeSimultaneously(VirtualKeyShort.LWIN, VirtualKeyShort.KEY_N);
        Thread.Sleep(2500);
        RunningApp.Capture("10 notification de Windows");
        Keyboard.Type(VirtualKeyShort.ESCAPE);
        app.Quit();
    }

    private static RunningApp Start(AppSettings settings) => new(settings: settings, arguments: "--background");

    private static TestProgram StartFullScreen(string kind = "normal")
    {
        var game = new TestProgram("fullscreen", kind);
        game.WaitForWindow();
        Thread.Sleep(500);
        var screen = ScreenSize();
        Mouse.Click(new Point(screen.Width / 2, screen.Height / 2));
        Assert.True(Until(() => GetForegroundWindow() == game.Process.MainWindowHandle));
        return game;
    }

    private static int ClicksOf(TestProgram game)
    {
        game.Process.Refresh();
        return int.Parse(game.Process.MainWindowTitle["Clicks: ".Length..], null);
    }

    private static bool IsAbove(nint first, nint second)
    {
        for (var window = GetTopWindow(0); window != 0; window = GetWindow(window, 2))
        {
            if (window == first || window == second)
            {
                return window == first;
            }
        }

        return false;
    }

    private static bool Near(Point place, int x, int y) => Math.Abs(place.X - x) <= 2 && Math.Abs(place.Y - y) <= 2;

    private static bool HasTrayIcon()
    {
        var icon = new IconPlace { Size = Marshal.SizeOf<IconPlace>(), Window = RunningApp.TrayWindow, Id = 1 };
        return Shell_NotifyIconGetRect(in icon, out _) == 0;
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(nint window, int index);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetTopWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint relation);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint first, nint second);

    [LibraryImport("shell32.dll")]
    private static partial int Shell_NotifyIconGetRect(in IconPlace icon, out Edges area);

    [StructLayout(LayoutKind.Sequential)]
    private struct IconPlace
    {
        public int Size;
        public nint Window;
        public int Id;
        public Guid Name;
    }
}
