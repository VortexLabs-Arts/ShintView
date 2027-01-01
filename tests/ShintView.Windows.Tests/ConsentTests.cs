using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using Microsoft.Win32;

namespace ShintView.Windows.Tests;

/// <summary>
/// The real question of Windows, on its protected screen. The account of GitHub is never asked, so ShintView runs with
/// a second administrator account, and a program with the rights of Windows presses Yes or No.
/// </summary>
public sealed partial class ConsentTests(ITestOutputHelper output) : IDisposable
{
    private const string Policies = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
    private const uint TopWindow = 2;
    private const uint LongestFreeze = 1000;
    private const uint Lock = 1;
    private const string User = "shintview-test";
    private static readonly string Secret = $"{Guid.NewGuid():N}aA!";
    private static readonly Lazy<bool> Account = new(CreateAccount);
    private readonly Dictionary<string, object?> _policies = [];
    private nint _window;

    [Fact]
    public void AfterAYesTheWindowComesBackOnceWithTheProgress()
    {
        using var other = OtherWindow();
        using var app = StartAnalysis();
        CoverWith(other);
        Answer("yes");
        WaitUntilAbove();
        app.Find("Analyzing the disk");
        Assert.NotEmpty(Process.GetProcessesByName("ShintView.Scanner"));
        RunningApp.Capture("2 apres oui");

        ClickBesideShintView();
        Thread.Sleep(500);
        var watch = Stopwatch.StartNew();
        while (!app.Shows("Analyze again") || watch.Elapsed < TimeSpan.FromSeconds(5))
        {
            Assert.Equal(other.Process.MainWindowHandle, GetForegroundWindow());
            Assert.Equal(other.Process.MainWindowHandle, Visible);
            Assert.True(watch.Elapsed < TimeSpan.FromMinutes(3));
            Thread.Sleep(20);
        }

        output.WriteLine($"Another window stayed in front for the {watch.Elapsed.TotalSeconds:0} s left");
        RunningApp.Capture("3 autre logiciel pendant l'analyse");
    }

    [Fact]
    public void AWindowPutAheadWithoutTheUserNeverHidesTheAnalysis()
    {
        using var other = OtherWindow();
        using var app = StartAnalysis();
        CoverWith(other);
        Answer("yes");
        WaitUntilAbove();
        PutInFront(other.Process.MainWindowHandle);
        RunningApp.WaitFor("ShintView in front again", () => Visible == _window ? "back" : null, 5);
        app.Find("Analyze again");
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(4))
        {
            Assert.Equal(_window, Visible);
            Thread.Sleep(50);
        }

        RunningApp.Capture("5 fin de l'analyse");
    }

    /// <summary>Windows may keep the keyboard for the other application: ShintView is then above it, without being the one in use.</summary>
    [Fact]
    public void AnApplicationThatKeptTheKeyboardComesAheadOnceClicked()
    {
        using var other = OtherWindow();
        using var app = StartAnalysis();
        CoverWith(other);
        Answer("yes");
        WaitUntilAbove();
        for (var attempt = 0; attempt < 5 && GetForegroundWindow() != other.Process.MainWindowHandle; attempt++)
        {
            PutInFront(other.Process.MainWindowHandle, keepsTheKeyboard: true);
            Thread.Sleep(1500);
        }

        Assert.Equal(other.Process.MainWindowHandle, GetForegroundWindow());
        Assert.Equal(_window, Visible);

        ClickBesideShintView();
        RunningApp.WaitFor("the application that was clicked", () => Visible == other.Process.MainWindowHandle ? "ahead" : null, 5);
        for (var watch = Stopwatch.StartNew(); watch.Elapsed < TimeSpan.FromSeconds(3); Thread.Sleep(50))
        {
            Assert.Equal(other.Process.MainWindowHandle, Visible);
        }
    }

    [Fact]
    public void AfterANoTheWindowComesBackWithTheNormalAnalysis()
    {
        using var other = OtherWindow();
        using var app = StartAnalysis();
        CoverWith(other);
        Answer("no");
        WaitUntilAbove();
        app.Find("Analyzing the disk");
        Assert.Empty(Process.GetProcessesByName("ShintView.Scanner"));
        RunningApp.Capture("4 apres non");
        PutInFront(other.Process.MainWindowHandle);
        RunningApp.WaitFor("ShintView in front again", () => Visible == _window ? "back" : null, 5);
    }

    public void Dispose()
    {
        using var key = Registry.LocalMachine.OpenSubKey(Policies, writable: true)!;
        foreach (var (name, value) in _policies)
        {
            if (value is null)
            {
                key.DeleteValue(name, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(name, value);
            }
        }
    }

    private static nint Visible => GetAncestor(WindowFromPoint(new Point(800, 500)), TopWindow);

    private static TestProgram OtherWindow()
    {
        var other = new TestProgram("window");
        other.WaitForWindow();
        Assert.True(MoveWindow(other.Process.MainWindowHandle, 100, 200, 900, 600, repaint: true));
        return other;
    }

    private static void CoverWith(TestProgram other)
    {
        RunningApp.PutAbove(other.Process.MainWindowHandle);
        Assert.Equal(other.Process.MainWindowHandle, Visible);
    }

    /// <summary>What Windows itself sometimes does once its question is closed: no mouse nor keyboard is used.</summary>
    private static void PutInFront(nint window, bool keepsTheKeyboard = false) =>
        RunningApp.WaitFor("the agreement of Windows", () => TryToPutInFront(window, keepsTheKeyboard) ? "done" : null, 10);

    private static bool TryToPutInFront(nint window, bool keepsTheKeyboard)
    {
        var front = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var mine = GetCurrentThreadId();
        if (!AttachThreadInput(mine, front, attach: true))
        {
            return false;
        }

        var isInFront = SetForegroundWindow(window);
        if (isInFront && keepsTheKeyboard)
        {
            LockSetForegroundWindow(Lock);
        }

        AttachThreadInput(mine, front, attach: false);
        return isInFront;
    }

    private static void ClickBesideShintView()
    {
        var covering = Visible;
        Mouse.Position = new System.Drawing.Point(200, 700);
        Thread.Sleep(500);
        Assert.Equal(covering, Visible);
        Mouse.Down();
        Thread.Sleep(150);
        Mouse.Up();
    }

    private void WaitUntilAbove()
    {
        RunningApp.WaitFor("the window above the others", () => IsAnswering() && Visible == _window ? "above" : null);
        for (var watch = Stopwatch.StartNew(); watch.Elapsed < TimeSpan.FromSeconds(2); Thread.Sleep(50))
        {
            Assert.True(IsAnswering());
        }

        Assert.Equal(_window, Visible);
        output.WriteLine($"Keyboard given back: {GetForegroundWindow() == _window}");
    }

    private bool IsAnswering()
    {
        Assert.True(SendMessageTimeout(_window, 0, 0, 0, 0, LongestFreeze, out _) != 0, "ShintView is frozen");
        return true;
    }

    private static bool CreateAccount()
    {
        TestDrive.Run("net.exe", "user", User, Secret, "/add", "/y");
        TestDrive.Run("net.exe", "localgroup", "Administrators", User, "/add");
        return true;
    }

    private RunningApp StartAnalysis()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test adds an administrator account.");
        Assert.True(Account.Value);
        using (var key = Registry.LocalMachine.OpenSubKey(Policies, writable: true)!)
        {
            foreach (var (name, value) in new[] { ("ConsentPromptBehaviorAdmin", 5), ("PromptOnSecureDesktop", 1) })
            {
                _policies[name] = key.GetValue(name);
                key.SetValue(name, value);
            }
        }

        var password = new SecureString();
        foreach (var letter in Secret)
        {
            password.AppendChar(letter);
        }

        var app = new RunningApp(Process.Start(new ProcessStartInfo(Places.App)
        {
            UserName = User, Password = password, Domain = ".", LoadUserProfile = true, UseShellExecute = false, WorkingDirectory = @"C:\",
        })!);
        if (RunningApp.WaitFor("the first page", () => app.Shows("Skip") ? "welcome" : app.Shows("Home") ? "home" : null, 60) == "welcome")
        {
            app.SkipWelcome();
        }

        app.ChooseDrive(@"C:\");
        app.Click("Fast analysis", ControlType.Button);
        RunningApp.WaitFor("the question of Windows", () => Process.GetProcessesByName("consent").FirstOrDefault());
        Thread.Sleep(3000);
        _window = app.Window.Properties.NativeWindowHandle.Value;
        Assert.NotEqual(_window, GetForegroundWindow());
        return app;
    }

    private void Answer(string answer)
    {
        var watch = Stopwatch.StartNew();
        using var helper = Process.Start(
            Environment.GetEnvironmentVariable("PSEXEC")!,
            ["-accepteula", "-nobanner", "-x", "-i", $"{Process.GetCurrentProcess().SessionId}", "-s", "-d", TestProgram.Location, $"consent-{answer}"]);
        helper.WaitForExit();
        RunningApp.WaitFor("the end of the question", () => Process.GetProcessesByName("consent").Length == 0 ? "gone" : null);
        output.WriteLine($"{answer}: answered in {watch.ElapsedMilliseconds} ms");
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static partial nint SendMessageTimeout(nint window, uint message, nint first, nint second, uint flags, uint patience, out nint answer);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LockSetForegroundWindow(uint code);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachThreadInput(uint thread, uint other, [MarshalAs(UnmanagedType.Bool)] bool attach);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint window, uint kind);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MoveWindow(nint window, int x, int y, int width, int height, [MarshalAs(UnmanagedType.Bool)] bool repaint);

    private readonly record struct Point(int X, int Y);
}
