using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using ShintView.Core.Settings;

namespace ShintView.Windows.Tests;

public sealed class AppTests(ITestOutputHelper output)
{
    [Fact]
    public void TheOpenWindowStaysLight()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.Find("What uses your PC the most");
        foreach (var page in new[] { "Home", "Programs" })
        {
            app.Click(page);
            Thread.Sleep(TimeSpan.FromSeconds(10));
            app.Process.Refresh();
            var before = app.Process.TotalProcessorTime;
            var watch = Stopwatch.StartNew();
            Thread.Sleep(TimeSpan.FromSeconds(30));
            app.Process.Refresh();
            var share = 100 * (app.Process.TotalProcessorTime - before) / watch.Elapsed / Environment.ProcessorCount;
            output.WriteLine($"{page} open: {share:0.0} % of the processor over 30 s");
            Assert.InRange(share, 0, 5);
        }

        app.Quit();
    }

    [Fact]
    public void TheRealAppOpensShowsThisPcAndStaysNearTheClock()
    {
        using var app = new RunningApp();
        _ = app.Window;
        output.WriteLine($"Window after {app.Watch.ElapsedMilliseconds} ms");
        app.Find("Choose your language");
        var desktop = FlaUI.Core.Capturing.Capture.MainScreen().OriginalBounds;
        Assert.True(desktop.Contains(app.Window.BoundingRectangle), $"{app.Window.BoundingRectangle} is outside {desktop}");
        output.WriteLine($"First screen readable after {app.Watch.ElapsedMilliseconds} ms");
        RunningApp.Capture("1 premier lancement");
        app.SkipWelcome();
        app.Find("What uses your PC the most");
        Thread.Sleep(3000);
        RunningApp.Capture("2 accueil");

        app.Click("Programs");
        app.Find("Windows Explorer");
        RunningApp.Capture("3 programmes");

        app.Window.Close();
        RunningApp.WaitFor("no window", () => app.HasWindow ? null : "closed");
        Assert.False(app.Process.HasExited);

        using var second = Process.Start(Places.App);
        Assert.True(second.WaitForExit(10_000));
        _ = app.Window;
        RunningApp.Capture("4 fenetre rouverte");
        app.Quit();
    }

    [Fact]
    public void AProgramIsClosedFromTheRealWindow()
    {
        using var app = new RunningApp();
        app.SkipWelcome();
        using var program = new TestProgram("window");
        program.WaitForWindow();
        app.Click("Programs");
        app.Window.SetForeground();
        app.Find("Search for a program", ControlType.Edit).AsTextBox().Enter("ShintView.Test");
        app.Click("Close ShintView.TestProgram", ControlType.Button);
        Assert.True(program.Process.WaitForExit(10_000));
        app.Quit();
    }

    [Fact]
    public void SettingsSurviveARestart()
    {
        using (var app = new RunningApp())
        {
            app.SkipWelcome();
            app.Click("Settings");
            app.Click("Français");
            app.Find("Accueil");
            Thread.Sleep(1000);
        }

        using var again = new RunningApp(isFirstLaunch: false);
        again.Find("Accueil");
        Assert.False(again.Shows("Choisissez votre langue"));
    }

    [Fact]
    public void ADamagedSettingsFileIsRepairedAndSaid()
    {
        using (var first = new RunningApp())
        {
            first.SkipWelcome();
            first.Quit();
        }

        var file = Path.Combine(Places.Settings, "settings.json");
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"volume\": 60", "\"volume\": -5", StringComparison.Ordinal));
        using var app = new RunningApp(isFirstLaunch: false);
        app.Click("Settings");
        app.Find("Your settings file was damaged. Anything unreadable is back to its original value.");
        RunningApp.Capture("5 reglages repares");
        app.Quit();
    }

    [Fact]
    public void TheBackgroundStartShowsNoWindow()
    {
        using (var first = new RunningApp())
        {
            first.SkipWelcome();
            first.Quit();
        }

        using var app = new RunningApp(isFirstLaunch: false, arguments: "--background");
        Thread.Sleep(4000);
        Assert.False(app.HasWindow);
        app.ChooseInTray("Open ShintView");
        app.Find("What uses your PC the most");
        app.Quit();
    }
}
