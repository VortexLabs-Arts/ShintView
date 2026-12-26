using FlaUI.Core.Definitions;
using ShintView.Core.Settings;

namespace ShintView.Windows.Tests;

public sealed class ComponentsTests(ITestOutputHelper output)
{
    [Fact]
    public void TheCopiedSheetHoldsNothingPersonal()
    {
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, ShowsWidget = false });
        app.Click("Components", ControlType.ListItem);
        RunningApp.WaitFor("the end of the reading", () => app.FindLast("Copy this list", ControlType.Button));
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
        app.Quit();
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
