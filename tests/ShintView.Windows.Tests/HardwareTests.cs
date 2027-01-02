using System.Diagnostics;
using System.Text.Json;
using ShintView.Core.Hardware;
using ShintView.Windows.Hardware;

namespace ShintView.Windows.Tests;

public sealed class HardwareTests(ITestOutputHelper output)
{
    [Fact]
    public async Task TheProcessorIsTheOneOfWindows()
    {
        var part = await ReadAsync<ProcessorPart>(PartKind.Processor);
        var windows = PowerShell.Ask("Get-CimInstance Win32_Processor | Select-Object Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed");
        Assert.Equal(MakerText.CleanModel(windows[0].GetProperty("Name").GetString()), part.Name);
        Assert.Equal(windows.Sum(one => one.GetProperty("NumberOfCores").GetInt32()), part.Cores);
        Assert.Equal(windows.Sum(one => one.GetProperty("NumberOfLogicalProcessors").GetInt32()), part.Threads);
        Assert.Equal(windows[0].GetProperty("MaxClockSpeed").GetInt32() / 1000.0, part.Gigahertz!.Value, 0.1);
    }

    [Fact]
    public async Task TheBoardIsTheOneOfWindows()
    {
        var part = await ReadAsync<BoardPart>(PartKind.Board);
        var windows = PowerShell.Ask("Get-CimInstance Win32_BaseBoard | Select-Object Manufacturer, Product")[0];
        var bios = PowerShell.Ask("Get-CimInstance Win32_BIOS | Select-Object SMBIOSBIOSVersion, @{n='Day';e={$_.ReleaseDate.ToUniversalTime().ToString('yyyy-MM-dd')}}")[0];
        Assert.Equal(MakerText.Clean(windows.GetProperty("Manufacturer").GetString()), part.Maker);
        Assert.Equal(MakerText.Clean(windows.GetProperty("Product").GetString()), part.Model);
        Assert.Equal(MakerText.Clean(bios.GetProperty("SMBIOSBIOSVersion").GetString()), part.BiosVersion);
        Assert.Equal(DateOnly.Parse(bios.GetProperty("Day").GetString()!, null), part.BiosDate);
    }

    [Fact]
    public async Task TheMemoryIsTheOneOfWindows()
    {
        var part = await ReadAsync<MemoryPart>(PartKind.Memory);
        var windows = PowerShell.Ask("Get-CimInstance Win32_PhysicalMemory | Select-Object Capacity, ConfiguredClockSpeed, Speed, SMBIOSMemoryType, Manufacturer, PartNumber");
        output.WriteLine(string.Join('\n', windows.Select(module => module.GetRawText())));
        Assert.Equal(windows.Sum(module => module.GetProperty("Capacity").GetInt64()), part.Total);
        Assert.Equal(windows.Length, part.Modules);
        Assert.True(part.Slots >= part.Modules);
        var speed = windows.Min(module => module.GetProperty("ConfiguredClockSpeed") is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : 0);
        Assert.Equal(speed == 0 ? null : speed, part.Speed);
        var rated = windows.Min(module => module.GetProperty("Speed") is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : 0);
        Assert.Equal(rated == 0 ? null : rated, part.RatedSpeed);
        output.WriteLine(string.Join('\n', part.Sticks!));
        Assert.Equal(
            windows.Select(module => (module.GetProperty("Capacity").GetInt64(), MakerText.CleanMemoryMaker(module.GetProperty("Manufacturer").GetString()), MakerText.CleanReference(module.GetProperty("PartNumber").GetString()))),
            part.Sticks!.Select(stick => (stick.Size!.Value, stick.Maker, stick.Reference)));
    }

    [Fact]
    public async Task TheGraphicsCardsAreRealOnes()
    {
        var part = await ReadAsync<GraphicsPart>(PartKind.Graphics);
        var windows = PowerShell.Ask("Get-CimInstance Win32_VideoController | Select-Object Name, DriverVersion, AdapterRAM");
        output.WriteLine($"{part.Cards.Count} cards here, {windows.Length} in Windows: {string.Join(", ", windows.Select(card => card.GetRawText()))}");
        Assert.Equal(
            windows.Any(card => !card.GetProperty("Name").GetString()!.StartsWith("Microsoft ", StringComparison.Ordinal)), part.Cards.Count > 0);
        Assert.All(part.Cards, card =>
        {
            Assert.Contains(card.Name, windows.Select(one => MakerText.CleanModel(one.GetProperty("Name").GetString())));
            Assert.DoesNotContain("Basic Render", card.Name, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task TheDrivesAreTheOnesOfWindows()
    {
        var part = await ReadAsync<DrivesPart>(PartKind.Drives);
        var windows = PowerShell.Ask("Get-CimInstance Win32_DiskDrive | Sort-Object Index | Select-Object Model, Size, Status");
        output.WriteLine(string.Join('\n', windows.Select(drive => drive.GetRawText())));
        Assert.Equal(windows.Length, part.Drives.Count);
        Assert.All(windows.Zip(part.Drives), pair =>
        {
            Assert.InRange(pair.Second.Size!.Value, pair.First.GetProperty("Size").GetInt64(), pair.First.GetProperty("Size").GetInt64() + (16L << 20));
            Assert.Equal(pair.First.GetProperty("Status").GetString() == "OK", pair.Second.Health == DriveHealth.Good);
        });
        var windowsDrive = int.Parse(PowerShell.Run("(Get-Partition -DriveLetter $env:SystemDrive[0]).DiskNumber"), null);
        Assert.Equal(windowsDrive, part.Drives.ToList().FindIndex(drive => drive.HoldsWindows));
        Assert.Single(part.Drives, drive => drive.HoldsWindows);
    }

    [Fact]
    public async Task TheScreenKeepsItsRealSizeWhateverTheZoom()
    {
        WindowsZoom.SeeRealPixels();
        var before = Assert.Single((await ReadAsync<ScreensPart>(PartKind.Screens)).Screens);
        Assert.Equal((WindowsDesk.ScreenSize().Width, WindowsDesk.ScreenSize().Height), (before.Width!.Value, before.Height!.Value));
        Assert.InRange(before.Hertz!.Value, 1, 500);
        Assert.True(before.BestHertz is null || before.BestHertz >= Math.Floor(before.Hertz.Value));
        using var zoom = new WindowsZoom();
        WindowsZoom.Change(150);
        Assert.Equal(before, Assert.Single((await ReadAsync<ScreensPart>(PartKind.Screens)).Screens));
    }

    [Fact]
    public async Task APcWithoutBatterySaysSo()
    {
        var part = await ReadAsync<BatteryPart>(PartKind.Battery);
        Assert.Equal(PowerShell.Ask("Get-CimInstance Win32_Battery").Length > 0, part.IsPresent);
    }

    [Fact]
    public async Task TheVersionOfWindowsIsTheRealOne()
    {
        var part = await ReadAsync<WindowsPart>(PartKind.Windows);
        var windows = PowerShell.Ask("Get-CimInstance Win32_OperatingSystem | Select-Object Caption, BuildNumber")[0];
        Assert.Equal(windows.GetProperty("Caption").GetString()!.Replace("Microsoft ", "", StringComparison.Ordinal).Trim(), part.Edition);
        Assert.StartsWith(windows.GetProperty("BuildNumber").GetString()!, part.Build, StringComparison.Ordinal);
        Assert.NotNull(part.Version);
    }

    [Fact]
    public async Task TheFaultyDevicesAreTheOnesOfWindows()
    {
        var part = await ReadAsync<DevicesPart>(PartKind.Devices);
        var windows = PowerShell.Ask("Get-PnpDevice -PresentOnly | Where-Object ConfigManagerErrorCode -ne 0 | Select-Object Class, @{n='Code';e={[int]$_.ConfigManagerErrorCode}}");
        output.WriteLine(string.Join('\n', windows.Select(device => device.GetRawText())));
        Assert.Equal(windows.Count(device => DeviceProblem.FaultOf(device.GetProperty("Code").GetInt32()) is not null), part.Faulty.Count);
    }

    [Fact]
    public async Task TheCableIsTheOneOfWindows()
    {
        var part = await ReadAsync<CablePart>(PartKind.Cable);
        var windows = PowerShell.Ask("Get-NetAdapter -Physical | Select-Object InterfaceDescription, PhysicalMediaType, @{n='Up';e={$_.Status -eq 'Up'}}, ReceiveLinkSpeed");
        output.WriteLine(string.Join('\n', windows.Select(card => card.GetRawText())));
        var plugged = windows.Where(card => card.GetProperty("PhysicalMediaType").GetString() is "802.3" or "Unspecified" && card.GetProperty("Up").GetBoolean()).ToArray();
        var cables = plugged.Where(card => card.GetProperty("PhysicalMediaType").GetString() == "802.3").ToArray();
        Assert.Equal(plugged.Length > 0, part.IsPlugged);
        Assert.Equal(cables.Length == 0 ? null : cables.Max(card => card.GetProperty("ReceiveLinkSpeed").GetInt64()), part.BitsPerSecond);
    }

    [Fact]
    public async Task TheLastRestartIsTheOneOfWindows()
    {
        var part = await ReadAsync<RestartPart>(PartKind.Restart);
        var minutes = double.Parse(PowerShell.Run("[int]((Get-Date) - (Get-CimInstance Win32_OperatingSystem).LastBootUpTime).TotalMinutes"), null);
        output.WriteLine($"{minutes} minutes in Windows");
        Assert.Equal(minutes, part.Since.TotalMinutes, 3.0);
    }

    [Fact]
    public async Task TheWaitingUpdateIsTheOneOfWindows()
    {
        var part = await ReadAsync<UpdatePart>(PartKind.Update);
        Assert.Equal(PowerShell.Run("(New-Object -ComObject Microsoft.Update.SystemInfo).RebootRequired"), $"{part.WaitsForRestart}");
    }

    [Fact]
    public async Task ThePowerModeIsTheOneOfWindows()
    {
        const string SavingPlan = "a1841308-3541-4fab-bc81-f71556f20b4a";
        var part = await ReadAsync<PowerPart>(PartKind.Power);
        var plan = PowerShell.Run("powercfg /getactivescheme");
        var line = PowerShell.Run("Add-Type -AssemblyName System.Windows.Forms; [Windows.Forms.SystemInformation]::PowerStatus.PowerLineStatus");
        output.WriteLine($"{plan}\n{line}");
        Assert.Equal(line switch { "Online" => true, "Offline" => false, _ => null }, part.IsPluggedIn);
        Assert.Equal(plan.Contains(SavingPlan, StringComparison.OrdinalIgnoreCase), part.SavesEnergy);
    }

    [Fact]
    public async Task ThePcWithoutSecurityCenterGivesNoOpinion()
    {
        var part = await ReadAsync<ProtectionPart>(PartKind.Protection);
        var products = PowerShell.Run("(Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue).displayName");
        var center = PowerShell.Run("(Get-Service wscsvc -ErrorAction SilentlyContinue).Status");
        output.WriteLine($"Security center: '{center}', antivirus: '{products}'");
        Assert.Equal(center == "Running", part.HasAntivirus is not null);
        Assert.Equal(center == "Running", part.HasFirewall is not null);
    }

    [Fact]
    public async Task EverythingIsReadInLessThanTenSeconds()
    {
        var hardware = new WindowsHardware();
        var watch = Stopwatch.StartNew();
        var parts = await Task.WhenAll(Enum.GetValues<PartKind>().Select(kind => hardware.ReadAsync(kind)));
        output.WriteLine($"{watch.ElapsedMilliseconds} ms");
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
        var analysis = new ComponentsAnalysis(DateTimeOffset.Now, [.. parts.OfType<PcPart>()]);
        output.WriteLine(string.Join('\n', PcChecks.Of(analysis).Select(check => $"{check.Kind}: {check.Result}")));
        Assert.Equal(parts.Length, analysis.Parts.Count);
    }

    private async Task<T> ReadAsync<T>(PartKind kind)
        where T : PcPart
    {
        var watch = Stopwatch.StartNew();
        var part = Assert.IsType<T>(await new WindowsHardware().ReadAsync(kind));
        var list = part switch
        {
            GraphicsPart graphics => string.Join('\n', graphics.Cards),
            DrivesPart drives => string.Join('\n', drives.Drives),
            ScreensPart screens => string.Join('\n', screens.Screens),
            DevicesPart devices => string.Join('\n', devices.Faulty),
            _ => "",
        };
        output.WriteLine($"{watch.ElapsedMilliseconds} ms: {part}\n{list}");
        return part;
    }
}
