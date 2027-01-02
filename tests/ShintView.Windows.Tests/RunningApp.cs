using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using ShintView.Core.Settings;

namespace ShintView.Windows.Tests;

public sealed partial class RunningApp : IDisposable
{
    private const uint TrayMessage = 0x0400 + 1;
    private const nint ContextMenu = 0x007B;
    private const nint NotificationPressed = 0x0400 + 5;
    private const int QuietTime = 6;
    private const nint AlwaysAbove = -1;
    private const nint NotAlwaysAbove = -2;
    private const uint SamePlaceAndSize = 0x0013;

    private readonly UIA3Automation _automation = new();

    public RunningApp(Process process)
    {
        Watch = Stopwatch.StartNew();
        Process = process;
    }

    public RunningApp(bool isFirstLaunch = true, AppSettings? settings = null, params string[] arguments)
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "These tests replace the settings of ShintView.");
        if (isFirstLaunch && Directory.Exists(Places.Settings))
        {
            Directory.Delete(Places.Settings, recursive: true);
        }

        if (settings is not null)
        {
            Assert.True(new SettingsFile(Path.Combine(Places.Settings, "settings.json")).Save(settings));
        }

        Watch = Stopwatch.StartNew();
        Process = Process.Start(Places.App, arguments);
    }

    public Stopwatch Watch { get; }

    public Process Process { get; }

    public static nint TrayWindow
    {
        get
        {
            var tray = FindWindowEx(0, 0, "ShintView.Tray", null);
            Assert.NotEqual(0, tray);
            return tray;
        }
    }

    public static bool HasTray => FindWindowEx(0, 0, "ShintView.Tray", null) != 0;

    public static nint StartingWindow => FindWindowEx(0, 0, "ShintView.Starting", null);

    public Window Window => WaitFor("the window", () => Process.HasExited
        ? throw new InvalidOperationException($"ShintView stopped by itself, with code {Process.ExitCode:X}.")
        : FindWindow());

    public bool HasWindow => FindWindow() is not null;

    public void WaitUntilInFront() => WaitFor(
        "the window in front of the others", () => Window.Properties.NativeWindowHandle.Value == GetForegroundWindow() ? "front" : null);

    public static T WaitFor<T>(string what, Func<T?> find, int seconds = 20)
        where T : class
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalSeconds < seconds)
        {
            if (find() is { } found)
            {
                return found;
            }

            Thread.Sleep(50);
        }

        Capture($"echec {what}");
        throw new TimeoutException($"Never seen: {what}");
    }

    public static async Task WaitForAsync(string what, Func<Task<bool>> isTrue, int seconds = 20)
    {
        for (var watch = Stopwatch.StartNew(); !await isTrue(); await Task.Delay(500))
        {
            Assert.True(watch.Elapsed.TotalSeconds < seconds, $"Never seen: {what}");
        }
    }

    public static void Capture(string name)
    {
        if (Environment.GetEnvironmentVariable("SHINTVIEW_CAPTURES") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            using var image = FlaUI.Core.Capturing.Capture.Screen();
            image.ToFile(Path.Combine(folder, $"{name}.png"));
        }
    }

    public static string DescribeWindows()
    {
        using var automation = new UIA3Automation();
        return string.Join('\n', automation.GetDesktop().FindAllChildren()
            .Where(window => window.Properties.ProcessId.ValueOrDefault == Environment.ProcessId)
            .SelectMany(window => window.FindAllDescendants().Prepend(window))
            .Select(part => $"{part.Properties.ControlType.ValueOrDefault} {part.Properties.ClassName.ValueOrDefault} {part.Properties.Name.ValueOrDefault}"));
    }

    public AutomationElement Find(string name, ControlType? type = null) => WaitFor(name, () => Window
        .FindAllDescendants(condition => condition.ByName(name))
        .FirstOrDefault(element => !element.IsOffscreen && (type is null || element.ControlType == type)));

    /// <summary>
    /// Presses a notification in the list of Windows. During the first hour of a new account, Windows asks programs to
    /// stay quiet: nothing is shown, and ShintView receives what Windows sends for a press. It answers only if it had sent one.
    /// </summary>
    public string PressNotification(string text, string capture)
    {
        var state = NotificationState();
        Capture($"{capture}, a l'instant");
        OpenNotifications();
        if (state == QuietTime)
        {
            Capture(capture);
            Assert.Null(OnDesktop(text));
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            PostMessage(TrayWindow, TrayMessage, 0, NotificationPressed);
        }
        else
        {
            var shown = WaitFor($"the notification {text}", () => OnDesktop(text));
            Capture(capture);
            shown.Click();
        }

        Thread.Sleep(1000);
        return $"{text}: {(state == QuietTime ? "kept quiet by Windows, press simulated" : $"shown and pressed, state {state}")}";
    }

    /// <summary>The machine of GitHub starts with "Do not disturb", which hides every notification.</summary>
    public void AllowNotifications()
    {
        if (NotificationState() == QuietTime)
        {
            return;
        }

        OpenNotifications();
        if (OnDesktop("Do not disturb is on") is not null)
        {
            _automation.FocusedElement().Click();
            WaitFor("the end of Do not disturb", () => OnDesktop("Do not disturb is on") is null ? "off" : null);
        }

        Capture("6 notifications permises");
        Keyboard.Type(VirtualKeyShort.ESCAPE);
        Thread.Sleep(500);
        Window.SetForeground();
        Thread.Sleep(500);
    }

    public AutomationElement? OnDesktop(string text) => _automation.GetDesktop().FindFirstDescendant(condition => condition.ByName(text));

    public bool Shows(string name) => FindWindow()?.FindFirstDescendant(condition => condition.ByName(name)) is { IsOffscreen: false };

    public void Click(string name, ControlType? type = null)
    {
        Find(name, type).Click();
        Thread.Sleep(300);
    }

    public AutomationElement FindLast(string name, ControlType type) => WaitFor(name, () => Window
        .FindAllDescendants(condition => condition.ByName(name).And(condition.ByControlType(type)))
        .LastOrDefault(element => !element.IsOffscreen && element.IsEnabled));

    public void WaitUntilGone(string name) => WaitFor($"the end of {name}", () => Shows(name) ? null : "gone");

    /// <summary>Windows sometimes opens a program behind the console of GitHub, which then gets the clicks.</summary>
    public static void PutAbove(nint window)
    {
        foreach (var place in new[] { AlwaysAbove, NotAlwaysAbove })
        {
            Assert.True(SetWindowPos(window, place, 0, 0, 0, 0, SamePlaceAndSize));
        }
    }

    public void AnalyzeDrive(string root)
    {
        ChooseDrive(root);
        Click("Analyze", ControlType.Button);
        Find("Analyze again", ControlType.Button);
    }

    public void ChooseDrive(string root)
    {
        PutAbove(Window.Properties.NativeWindowHandle.Value);
        Click("Disk", ControlType.ListItem);
        Click("Choose a disk", ControlType.ComboBox);
        WaitFor("the drive", () => Window.FindAllDescendants(condition => condition.ByControlType(ControlType.ListItem))
            .FirstOrDefault(item => item.Name.Contains($"({root[..2]})", StringComparison.Ordinal))).Click();
    }

    public void SkipWelcome(string noUpdates = "No, don't look for them")
    {
        Click("Skip", ControlType.Button);
        Click("Skip", ControlType.Button);
        Click(noUpdates, ControlType.RadioButton);
        Click("Finish", ControlType.Button);

        Find("Home");
    }

    public void ChooseInTray(string name)
    {
        var tray = TrayWindow;
        PostMessage(tray, TrayMessage, (300 << 16) | 300, ContextMenu);
        var item = WaitFor($"menu {name}", () => _automation.GetDesktop()
            .FindFirstDescendant(condition => condition.Menu())?
            .FindFirstDescendant(condition => condition.ByName(name)));
        Capture("menu de l'icone");
        item.Click();
        Thread.Sleep(300);
    }

    public void Quit(string label = "Quit ShintView")
    {
        // Without this, Windows gives no exit code for a program that the test did not start itself.
        _ = Process.SafeHandle;
        ChooseInTray(label);
        Assert.True(Process.WaitForExit(10_000));
        Assert.Equal(0, Process.ExitCode);
    }

    public void Dispose()
    {
        if (!Process.HasExited)
        {
            Process.Kill();
            Process.WaitForExit();
        }

        Process.Dispose();
        _automation.Dispose();
    }

    public static int NotificationState()
    {
        Assert.Equal(0, SHQueryUserNotificationState(out var state));
        return state;
    }

    private static void OpenNotifications()
    {
        Keyboard.TypeSimultaneously(VirtualKeyShort.LWIN, VirtualKeyShort.KEY_N);
        Thread.Sleep(2000);
    }

    private Window? FindWindow() => _automation.GetDesktop()
        .FindFirstChild(condition => condition.ByName("ShintView").And(condition.ByProcessId(Process.Id)))?.AsWindow();

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string kind, string? title);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint first, nint second);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
