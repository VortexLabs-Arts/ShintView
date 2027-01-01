using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using ShintView.Core.Hardware;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Desktop;

namespace ShintView.Windows.Tests;

public sealed class ComponentsTests(ITestOutputHelper output)
{
    private static readonly string Kept = Path.Combine(Places.Settings, "components.json");

    [Fact]
    public void TheAnalysisIsKeptErasedAndHoldsNothingPersonal()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, ShowsWidget = false });
        app.Click("Components", ControlType.ListItem);
        app.Find("Analyze my components", ControlType.Button);
        RunningApp.Capture("5 composants avant l'analyse");
        Assert.False(File.Exists(Kept));
        app.Find("Analyze my components", ControlType.Button).Click();
        var watch = Stopwatch.StartNew();
        app.Find("Analyze again", ControlType.Button);
        output.WriteLine($"Analyzed in {watch.Elapsed.TotalSeconds:0.0} s");
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
        Thread.Sleep(500);
        RunningApp.Capture("5 composants de cette machine");
        PowerShell.Run("Set-Clipboard -Value 'nothing yet'");
        app.Click("Copy this list", ControlType.Button);
        var sheet = PowerShell.Run("Get-Clipboard -Raw");
        output.WriteLine(sheet);
        Assert.Contains("Windows Server", sheet, StringComparison.Ordinal);
        Assert.True(sheet.Split('\n').Length > 20);
        Assert.All((string[])["Processor", "Motherboard", "Memory (RAM)", "Disks", "Screen", "Battery", "Windows"], part => Assert.Contains(
            sheet.Split('\n'), line => line.StartsWith($"{part}: ", StringComparison.Ordinal) && !line.Contains("Not available", StringComparison.Ordinal)));

        var secrets = Secrets();
        Assert.InRange(secrets.Count, 8, 200);
        Assert.All(secrets, secret => Assert.False(
            sheet.Contains(secret.Value, StringComparison.OrdinalIgnoreCase), $"the sheet says the {secret.Key}"));
        var file = File.ReadAllText(Kept);
        output.WriteLine(file);
        Assert.All(secrets, secret => Assert.False(
            file.Contains(secret.Value, StringComparison.OrdinalIgnoreCase), $"the kept file says the {secret.Key}"));
        app.Quit();

        using var restarted = new RunningApp(isFirstLaunch: false);
        restarted.Click("Components", ControlType.ListItem);
        restarted.Find("Analyze again", ControlType.Button);
        RunningApp.Capture("5 composants apres redemarrage de ShintView");
        Assert.Equal(file, File.ReadAllText(Kept));
        restarted.Click("Erase this analysis", ControlType.Button);
        restarted.Find("Analyze my components", ControlType.Button);
        Assert.False(File.Exists(Kept));
        restarted.Quit();
    }

    [Fact]
    public void TheCopiedDiagnosisIsTheShownTextAndHoldsNothingPersonal()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, ShowsWidget = false });
        app.Click("Copy my diagnosis", ControlType.Button);
        app.Find("Your diagnosis, for someone who helps you");
        RunningApp.Capture("6 diagnostic de cette machine");
        PowerShell.Run("Set-Clipboard -Value 'nothing yet'");
        app.Click("Copy", ControlType.Button);
        var report = PowerShell.Run("Get-Clipboard -Raw");
        output.WriteLine(report);
        Assert.Contains("State of my PC", report, StringComparison.Ordinal);
        Assert.Contains("Windows Server", report, StringComparison.Ordinal);
        Assert.All((string[])["Processor", "Memory (RAM)", "Disk"], line => Assert.Contains(
            report.Split('\n'), shown => shown.StartsWith(line, StringComparison.Ordinal)));
        Assert.All(Secrets(), secret => Assert.False(
            report.Contains(secret.Value, StringComparison.OrdinalIgnoreCase), $"the diagnosis says the {secret.Key}"));
        app.Quit();
    }

    [Fact]
    public void TheEndAndThePauseAreToldByWindows()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, ShowsWidget = false });
        output.WriteLine($"Notification state of Windows: {RunningApp.NotificationState()}");
        app.AllowNotifications();
        app.Click("Components", ControlType.ListItem);
        var analyze = app.Find("Analyze my components", ControlType.Button);
        app.Window.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Minimized);
        Thread.Sleep(500);
        analyze.Patterns.Invoke.Pattern.Invoke();
        RunningApp.WaitFor("the end of the analysis", () => File.Exists(Kept) ? "kept" : null);
        output.WriteLine(app.PressNotification("The analysis is finished", "7 analyse finie"));
        Assert.Equal(WindowVisualState.Normal, app.Window.Patterns.Window.Pattern.WindowVisualState.Value);
        app.Find("Analyze again", ControlType.Button);

        for (var turn = 1; turn < AnalysisLimit.MostPerPeriod; turn++)
        {
            var before = File.GetLastWriteTimeUtc(Kept);
            app.FindLast("Analyze again", ControlType.Button).Click();
            RunningApp.WaitFor("another analysis", () => File.GetLastWriteTimeUtc(Kept) > before ? "kept" : null);
        }

        var last = File.GetLastWriteTimeUtc(Kept);
        app.FindLast("Analyze again", ControlType.Button).Click();
        app.Find("Your components have not changed. Here is your last analysis.");
        Assert.False(app.Find("Analyze again", ControlType.Button).IsEnabled);
        RunningApp.Capture("8 pause");
        app.Click("Home", ControlType.ListItem);
        output.WriteLine(app.PressNotification("Your components have not changed. Here is your last analysis.", "8 pause dite par Windows"));
        app.Find("Analyze again", ControlType.Button);
        app.Find("Your components have not changed. Here is your last analysis.");
        Assert.Equal(last, File.GetLastWriteTimeUtc(Kept));
        app.Quit();
    }

    [Theory]
    [InlineData(WindowsPage.Display, "Display")]
    [InlineData(WindowsPage.Cable, "Ethernet")]
    [InlineData(WindowsPage.Update, "Windows Update")]
    [InlineData(WindowsPage.Drivers, "Optional updates")]
    [InlineData(WindowsPage.Power, "Power")]
    [InlineData(WindowsPage.Security, "Windows Security")]
    [InlineData(WindowsPage.Drives, "Disks & volumes")]
    [InlineData(WindowsPage.Applications, "Installed apps")]
    [InlineData(WindowsPage.RemoteDesktop, "Remote Desktop")]
    public void EachPageOfWindowsOpens(WindowsPage page, string title)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test closes the settings of Windows.");
        new WindowsPages().Open(page);
        using var automation = new UIA3Automation();
        var found = RunningApp.WaitFor($"{page}", () => automation.GetDesktop()
            .FindFirstChild(condition => condition.ByName("Settings"))?
            .FindAllDescendants(condition => condition.ByName(title))
            .FirstOrDefault(text => !text.IsOffscreen && text.ControlType != ControlType.ListItem));
        output.WriteLine($"{found.ControlType} {found.Name}");
        RunningApp.Capture($"9 page de Windows {page}");
        CloseSettings();
    }

    [Fact]
    public void TheEncryptionPageOpensTheSettingsEvenWhereWindowsHasNoEncryption()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test closes the settings of Windows.");
        new WindowsPages().Open(WindowsPage.Encryption);
        using var automation = new UIA3Automation();
        RunningApp.WaitFor("the settings", () => automation.GetDesktop().FindFirstChild(condition => condition.ByName("Settings")));
        Thread.Sleep(2000);
        RunningApp.Capture("9 page de Windows Encryption");
        CloseSettings();
    }

    [Fact]
    public void TheAccountControlPageOpens()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test closes a window of Windows.");
        new WindowsPages().Open(WindowsPage.AccountControl);
        using var automation = new UIA3Automation();
        var found = RunningApp.WaitFor("the account control", () => automation.GetDesktop().FindFirstChild(condition => condition.ByName("User Account Control Settings")));
        RunningApp.Capture("9 page de Windows AccountControl");
        found.AsWindow().Close();
    }

    private static void CloseSettings()
    {
        foreach (var settings in Process.GetProcessesByName("SystemSettings"))
        {
            settings.Kill();
            settings.WaitForExit();
        }
    }

    private Dictionary<string, string> Secrets()
    {
        const int Shortest = 4;
        var lines = PowerShell.Run(
            """
            function Tell($name, $values) { $n = 0; foreach ($value in $values) { "$name $((++$n))=$value" } }
            Tell 'user name' @($env:USERNAME, [Environment]::UserName, (Split-Path $env:USERPROFILE -Leaf))
            Tell 'PC name' @($env:COMPUTERNAME, [Net.Dns]::GetHostName())
            Tell 'BIOS serial' (Get-CimInstance Win32_BIOS).SerialNumber
            Tell 'board serial' (Get-CimInstance Win32_BaseBoard).SerialNumber
            Tell 'case serial' (Get-CimInstance Win32_SystemEnclosure).SerialNumber
            Tell 'PC number' (Get-CimInstance Win32_ComputerSystemProduct | ForEach-Object { $_.UUID; $_.IdentifyingNumber })
            Tell 'Windows number' (Get-CimInstance Win32_OperatingSystem).SerialNumber
            Tell 'processor number' (Get-CimInstance Win32_Processor).ProcessorId
            Tell 'memory serial' (Get-CimInstance Win32_PhysicalMemory).SerialNumber
            Tell 'drive serial' (Get-PhysicalDisk | ForEach-Object { $_.SerialNumber; $_.UniqueId })
            Tell 'volume serial' (Get-CimInstance Win32_LogicalDisk).VolumeSerialNumber
            Tell 'network address' (Get-NetIPAddress).IPAddress
            Tell 'network card' (Get-NetAdapter | ForEach-Object { $_.MacAddress; $_.MacAddress -replace '-', ':'; $_.MacAddress -replace '-', '' })
            """).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var secrets = lines.Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(line => line is [_, { Length: >= Shortest } value] && !string.Equals(value, "None", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(line => line[0], line => line[1]);
        output.WriteLine($"Looked for: {string.Join(", ", secrets.Keys)}");
        return secrets;
    }
}
