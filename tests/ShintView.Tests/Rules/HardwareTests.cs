using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Hardware;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class HardwareTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("  TO BE FILLED  BY O.E.M. ")]
    [InlineData("Default string")]
    [InlineData("System Product Name")]
    [InlineData("Not Specified")]
    [InlineData("0000000000")]
    [InlineData("-")]
    [InlineData("...")]
    [InlineData("To be filled by O.E.M")]
    [InlineData("Filled By O.E.M.")]
    [InlineData("Type2 - Board Product Name1")]
    [InlineData("Type2 - Board Manufacturer")]
    [InlineData("Product Name")]
    [InlineData("Board Product Name")]
    [InlineData("BaseBoard Product Name")]
    [InlineData("Base Board Manufacturer")]
    [InlineData("Not Defined")]
    [InlineData("OEM_Unknown")]
    [InlineData("No Asset Information")]
    public void NamesLeftEmptyByTheMakerAreNotNames(string? text) => Assert.Null(MakerText.Clean(text));

    [Theory]
    [InlineData("  PRIME   Z790-P ", "PRIME Z790-P")]
    [InlineData("21K3", "21K3")]
    [InlineData("Intel(R) Core(TM) i5-8250U", "Intel(R) Core(TM) i5-8250U")]
    public void RealNamesAreKept(string text, string expected) => Assert.Equal(expected, MakerText.Clean(text));

    [Theory]
    [InlineData("Intel(R) Core(TM) i5-8250U CPU @ 1.60GHz", "Intel Core i5-8250U")]
    [InlineData("13th Gen Intel(R) Core(TM) i7-13700K", "13th Gen Intel Core i7-13700K")]
    [InlineData("AMD Ryzen 9 5950X 16-Core Processor            ", "AMD Ryzen 9 5950X")]
    [InlineData("AMD Ryzen 7 7840U w/ Radeon 780M Graphics", "AMD Ryzen 7 7840U")]
    [InlineData("AMD FX(tm)-6300 Six-Core Processor", "AMD FX-6300")]
    [InlineData("AMD Radeon(TM) 780M", "AMD Radeon 780M")]
    [InlineData("NVIDIA GeForce RTX 4070", "NVIDIA GeForce RTX 4070")]
    [InlineData("To be filled by O.E.M.", null)]
    public void ModelsAreShortenedWithoutLosingTheirName(string text, string? expected) => Assert.Equal(expected, MakerText.CleanModel(text));

    [Fact]
    public void TheMemoryOfATowerIsRead()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1), SampleMemoryTable.Module(1, 0x7FFF, 0x22, 5600, longSize: 32768, realSpeed: 6000),
            SampleMemoryTable.Empty(1), SampleMemoryTable.Module(1, 16384, 0x22, 6000, realSpeed: 5200), SampleMemoryTable.Empty(1));
        Assert.Equal(
            new MemoryPart { Total = 48L << 30, Kind = "DDR5", Speed = 5200, RatedSpeed = 5600, Modules = 2, Slots = 4 }, MemoryTable.Read(table));
    }

    [Fact]
    public void AMemoryChipThatIsNotForWindowsIsNotCounted()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1, use: 5), SampleMemoryTable.Module(1, 16, 9, 0),
            SampleMemoryTable.Bank(2), SampleMemoryTable.Module(2, 8192, 0x1A, 3200, realSpeed: 3200));
        Assert.Equal(new MemoryPart { Total = 8L << 30, Kind = "DDR4", Speed = 3200, RatedSpeed = 3200, Modules = 1, Slots = 1 }, MemoryTable.Read(table));
    }

    [Fact]
    public void WhatThePcDoesNotSayAboutItsMemoryStaysUnknown()
    {
        var table = SampleMemoryTable.Of(SampleMemoryTable.Bank(1), SampleMemoryTable.Module(1, 0xFFFF, 2, 0), SampleMemoryTable.Module(1, 4096, 0x18, 1600));
        Assert.Equal(new MemoryPart { Modules = 2, Slots = 2 }, MemoryTable.Read(table));
        Assert.Equal(new MemoryPart(), MemoryTable.Read([]));
        Assert.Equal(new MemoryPart(), MemoryTable.Read(SampleMemoryTable.Of()));
    }

    [Theory]
    [InlineData(0x05)]
    [InlineData(0x0B)]
    public void MemorySolderedToTheBoardIsNotCountedAsModules(byte shape)
    {
        var chip = SampleMemoryTable.Module(1, 2048, 0x23, 6400, realSpeed: 6400, shape: shape);
        var table = SampleMemoryTable.Of([SampleMemoryTable.Bank(1), .. Enumerable.Repeat(chip, 8)]);
        Assert.Equal(new MemoryPart { Total = 16L << 30, Kind = "LPDDR5", Speed = 6400, RatedSpeed = 6400 }, MemoryTable.Read(table));
    }

    [Fact]
    public void TheBatteriesOfThePcAreAddedUp()
    {
        var (first, second, powerCuts) = (new BatteryReading(true, 24_000, 18_000), new BatteryReading(true, 48_000, 42_000), new BatteryReading(false, 9_000, 9_000));
        Assert.Equal(new BatteryPart { DesignedCapacity = 72_000, FullCapacity = 60_000 }, BatteryPart.From([first, second, powerCuts]));
        Assert.Equal(new BatteryPart { IsPresent = false }, BatteryPart.From([powerCuts]));
        Assert.Equal(new BatteryPart(), BatteryPart.From([first, null]));
        Assert.Equal(new BatteryPart(), BatteryPart.From([powerCuts, null]));
        Assert.Equal(new BatteryPart(), BatteryPart.From([]));
        Assert.Null(BatteryPart.From([first, new BatteryReading(true, null, 42_000)]).KeptPercent);
    }

    [Fact]
    public void ADamagedMemoryTableNeverStopsShintView()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1), SampleMemoryTable.Module(1, 0x7FFF, 0x22, 5600, longSize: 32768, realSpeed: 6000), SampleMemoryTable.Empty(1));
        var random = new Random(11);
        for (var turn = 0; turn < 20_000; turn++)
        {
            var broken = table[..random.Next(table.Length + 1)];
            for (var change = 0; change < 3 && broken.Length > 0; change++)
            {
                broken[random.Next(broken.Length)] = (byte)random.Next(256);
            }

            MemoryTable.Read(broken);
        }
    }

    [Fact]
    public void BatteryWearNeedsBothNumbers()
    {
        Assert.Equal(84, new BatteryPart { DesignedCapacity = 52_500, FullCapacity = 44_100 }.KeptPercent);
        Assert.Equal(100, new BatteryPart { DesignedCapacity = 50_000, FullCapacity = 51_000 }.KeptPercent);
        Assert.Null(new BatteryPart { FullCapacity = 44_100 }.KeptPercent);
        Assert.Null(new BatteryPart { DesignedCapacity = 0, FullCapacity = 44_100 }.KeptPercent);
    }

    // The numbers are those of Microsoft's MSFT_StorageFaultDomain page: 5 predictive failure, 0xD007 input or output error.
    [AvaloniaTheory]
    [InlineData(0, new[] { 2 }, DriveHealth.Good, "Windows reports no problem.")]
    [InlineData(1, new[] { 5 }, DriveHealth.FailurePredicted, "Windows expects a failure")]
    [InlineData(0, new[] { 2, 5 }, DriveHealth.FailurePredicted, "Windows expects a failure")]
    [InlineData(1, new[] { 3 }, DriveHealth.Errors, "Windows reports errors on this disk")]
    [InlineData(1, new[] { 0xD007 }, DriveHealth.Errors, "Windows reports errors on this disk")]
    [InlineData(2, new int[0], DriveHealth.Errors, "Windows reports errors on this disk")]
    [InlineData(0, new[] { 6 }, DriveHealth.Errors, "Windows reports errors on this disk")]
    [InlineData(0, new int[0], DriveHealth.Good, "Windows reports no problem.")]
    [InlineData(0, new[] { 3 }, DriveHealth.Unknown, null)]
    [InlineData(5, new[] { 0 }, DriveHealth.Unknown, null)]
    [InlineData(null, new int[0], DriveHealth.Unknown, null)]
    public void AFailureIsOnlyAnnouncedWhenWindowsPredictsIt(int? health, int[] states, DriveHealth expected, string? sentence)
    {
        Texts.Current.Use("en");
        var found = DriveStatus.Of(health, states);
        Assert.Equal(expected, found);
        var row = new PartRow(PartKind.Drives) { Part = new DrivesPart([new PhysicalDrive { Health = found }]) };
        PartText.Describe(row);
        Assert.Equal(expected is DriveHealth.Errors or DriveHealth.FailurePredicted, row.HasProblem);
        Assert.EndsWith(sentence is null ? "Disk." : "", row.Sentence, StringComparison.Ordinal);
        Assert.Contains(sentence ?? "", row.Sentence, StringComparison.Ordinal);
    }
}
