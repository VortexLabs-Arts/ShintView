using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using ShintView.Core.Settings;

namespace ShintView.Windows.Tests;

public sealed class AppTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Home", 300)]
    [InlineData("Programs", 30)]
    public void TheOpenWindowStaysLight(string page, int seconds)
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.Find("What uses your PC the most");
        app.Click(page);
        Thread.Sleep(TimeSpan.FromSeconds(30));
        app.Process.Refresh();
        var start = app.Process.TotalProcessorTime;
        var last = start;
        var highest = 0.0;
        var watch = Stopwatch.StartNew();
        for (var step = 1; step <= seconds / 10; step++)
        {
            var before = watch.Elapsed;
            Thread.Sleep(TimeSpan.FromSeconds(step * 10) - before);
            app.Process.Refresh();
            var now = app.Process.TotalProcessorTime;
            highest = Math.Max(highest, Share(now - last, watch.Elapsed - before));
            last = now;
        }

        var average = Share(last - start, watch.Elapsed);
        output.WriteLine($"{page} open for {seconds} s: {average:0.00} % of the processor on average, {highest:0.00} % at most over 10 s, {app.Process.WorkingSet64 / 1048576} MB");
        RunningApp.Capture($"6 {page} apres {seconds} s");
        Assert.InRange(average, 0, 3);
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
    public void ASmallWindowShowsAtOnceThatShintViewStarts()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "fr" });
        RunningApp.WaitFor("the small window", () => RunningApp.StartingWindow == 0 ? null : "seen");
        output.WriteLine($"Small window after {app.Watch.ElapsedMilliseconds} ms");
        RunningApp.Capture("0 demarrage");
        _ = app.Window;
        output.WriteLine($"Window after {app.Watch.ElapsedMilliseconds} ms");
        RunningApp.WaitFor("the end of the small window", () => RunningApp.StartingWindow == 0 ? "gone" : null);
        app.WaitUntilInFront();
        app.Find("Accueil");
        output.WriteLine($"Home readable after {app.Watch.ElapsedMilliseconds} ms");
        app.Quit("Quitter ShintView");
    }

    [Fact]
    public void StartingAgainShowsTheWindowOfTheBackgroundApp()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" }, arguments: "--background");
        RunningApp.WaitFor("the icon near the clock", () => RunningApp.HasTray ? "seen" : null);
        Assert.False(app.HasWindow);
        for (var time = 1; time <= 2; time++)
        {
            var watch = Stopwatch.StartNew();
            using var second = Process.Start(Places.App);
            _ = app.Window;
            output.WriteLine($"Shown again after {watch.ElapsedMilliseconds} ms");
            Assert.True(second.WaitForExit(10_000));
            Assert.Equal(0, RunningApp.StartingWindow);
            app.Find("What uses your PC the most");
            app.Window.Close();
            RunningApp.WaitFor("no window", () => app.HasWindow ? null : "closed");
        }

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
    public void AnApplicationIsAddedToStartupAndRemovedFromTheRealWindow()
    {
        using var menu = new StartMenu();
        StartMenu.Write(StartMenu.Mine, Places.TestProgram);
        using var app = new RunningApp();
        app.SkipWelcome();
        app.Click("Programs");
        app.Window.SetForeground();
        RunningApp.WaitFor("the startup tab", () => app.Window.FindAllDescendants(condition => condition.ByControlType(ControlType.ListItem))
            .FirstOrDefault(tab => tab.Name.StartsWith("At startup", StringComparison.Ordinal))).Click();
        app.Click("Add an app", ControlType.Button);
        RunningApp.WaitFor("the applications of this PC", () => app.Find("Your apps").FindFirstDescendant(condition => condition.ByControlType(ControlType.ListItem)));
        Thread.Sleep(1000);
        RunningApp.Capture("7 ajouter au demarrage, liste");
        app.Find("Search for an app", ControlType.Edit).AsTextBox().Enter(StartMenu.Name);
        app.Click(StartMenu.Name, ControlType.ListItem);
        app.Click("Choose", ControlType.Button);
        app.Find($"Add {StartMenu.Name} to startup?");
        RunningApp.Capture("8 ajouter au demarrage, confirmation");
        Assert.False(File.Exists(StartMenu.Added));
        app.Click("Add to startup", ControlType.Button);

        app.Click("Disable ShintView.TestProgram at startup", ControlType.Button);
        RunningApp.Capture("9 ajouter au demarrage, desactiver");
        app.Click("Disable", ControlType.Button);
        app.Find("Enable ShintView.TestProgram at startup", ControlType.Button);
        app.Click("Remove ShintView.TestProgram from startup", ControlType.Button);
        RunningApp.Capture("10 ajouter au demarrage, retirer");
        app.Click("Remove from startup", ControlType.Button);
        app.WaitUntilGone("Enable ShintView.TestProgram at startup");
        Assert.True(File.Exists(StartMenu.InBin(StartMenu.Added)));
        menu.CheckNothingIsLeft();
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

    private static double Share(TimeSpan used, TimeSpan elapsed) => 100 * used / elapsed / Environment.ProcessorCount;
}
