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
        var windows = PowerShell.Ask("Get-CimInstance Win32_PhysicalMemory | Select-Object Capacity, ConfiguredClockSpeed, SMBIOSMemoryType");
        output.WriteLine(string.Join('\n', windows.Select(module => module.GetRawText())));
        Assert.Equal(windows.Sum(module => module.GetProperty("Capacity").GetInt64()), part.Total);
        Assert.Equal(windows.Length, part.Modules);
        Assert.True(part.Slots >= part.Modules);
        var speed = windows.Min(module => module.GetProperty("ConfiguredClockSpeed") is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : 0);
        Assert.Equal(speed == 0 ? null : speed, part.Speed);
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
    }

    [Fact]
    public async Task TheScreenKeepsItsRealSizeWhateverTheZoom()
    {
        WindowsZoom.SeeRealPixels();
        var before = Assert.Single((await ReadAsync<ScreensPart>(PartKind.Screens)).Screens);
        Assert.Equal((WindowsDesk.ScreenSize().Width, WindowsDesk.ScreenSize().Height), (before.Width!.Value, before.Height!.Value));
        Assert.InRange(before.Hertz!.Value, 1, 500);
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
            _ => "",
        };
        output.WriteLine($"{watch.ElapsedMilliseconds} ms: {part}\n{list}");
        return part;
    }
}
