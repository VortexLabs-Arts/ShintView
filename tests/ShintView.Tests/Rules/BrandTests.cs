using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Hardware;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class BrandTests
{
    [Fact]
    public void EachModuleKeepsItsOwnBrandReferenceSizeAndSpeed()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1),
            SampleMemoryTable.Named(1, 16384, 0x1A, 3200, "Kingston", "KF432C16BB/16   ", realSpeed: 3200),
            SampleMemoryTable.Empty(1),
            SampleMemoryTable.Named(1, 8192, 0x1A, 2666, "G Skill Intl", "F4-2666C18-8GRS", realSpeed: 2400));
        Assert.Equal(
            [
                new MemoryStick { Place = "DIMM A1", Maker = "Kingston", Reference = "KF432C16BB/16", Size = 16L << 30, Speed = 3200 },
                new MemoryStick { Place = "DIMM A1", Maker = "G Skill Intl", Reference = "F4-2666C18-8GRS", Size = 8L << 30, Speed = 2400 },
            ],
            MemoryTable.ReadSticks(table));
    }

    [Theory]
    [InlineData("Corsair", "Corsair")]
    [InlineData("  Micron Technology ", "Micron Technology")]
    [InlineData("SK Hynix", "SK Hynix")]
    [InlineData("A-DATA Technology", "A-DATA Technology")]
    [InlineData("Team Group Inc.", "Team Group Inc.")]
    [InlineData("PNY", "PNY")]
    [InlineData("   ", null)]
    [InlineData("04CB", null)]
    [InlineData("0x0198", null)]
    [InlineData("80CE000080CE", null)]
    [InlineData("859B", null)]
    [InlineData("FFFF", null)]
    [InlineData("Unknown (029E)", null)]
    [InlineData("Manufacturer0", null)]
    [InlineData("A1_Manufacturer0", null)]
    [InlineData("JEDEC ID:80 2C", null)]
    [InlineData("Undefined", null)]
    [InlineData("[Empty]", null)]
    [InlineData("NO DIMM", null)]
    [InlineData("To Be Filled By O.E.M.", null)]
    [InlineData("\u0001\u0002?#", null)]
    public void AMakerOfMemoryIsAReadableNameOrNothing(string written, string? expected)
    {
        var table = SampleMemoryTable.Of(SampleMemoryTable.Bank(1), SampleMemoryTable.Named(1, 8192, 0x1A, 3200, written, "REF-123"));
        Assert.Equal(expected, Assert.Single(MemoryTable.ReadSticks(table)).Maker);
    }

    [Theory]
    [InlineData("CMK32GX5M2B6000C36", "CMK32GX5M2B6000C36")]
    [InlineData("9905584-014.A00LF", "9905584-014.A00LF")]
    [InlineData("                  ", null)]
    [InlineData("PartNum0", null)]
    [InlineData("Array1_PartNumber0", null)]
    [InlineData("ModulePartNumber00", null)]
    [InlineData("0000000000", null)]
    [InlineData("\u0003??\u0001", null)]
    public void AReferenceIsARealOneOrNothing(string written, string? expected)
    {
        var table = SampleMemoryTable.Of(SampleMemoryTable.Bank(1), SampleMemoryTable.Named(1, 8192, 0x1A, 3200, "Corsair", written));
        Assert.Equal(expected, Assert.Single(MemoryTable.ReadSticks(table)).Reference);
    }

    [Fact]
    public void MemorySolderedToTheBoardCountsAsOne()
    {
        var chip = SampleMemoryTable.Named(1, 2048, 0x23, 6400, "Samsung", "K3LKCKC0BM", realSpeed: 6400, shape: 5);
        var other = SampleMemoryTable.Named(1, 2048, 0x23, 6400, "Micron", "K3LKCKC0BM", realSpeed: 6400, shape: 5);
        Assert.Equal(
            new MemoryStick { IsSoldered = true, Maker = "Samsung", Reference = "K3LKCKC0BM", Size = 8L << 30, Speed = 6400 },
            Assert.Single(MemoryTable.ReadSticks(SampleMemoryTable.Of([SampleMemoryTable.Bank(1), .. Enumerable.Repeat(chip, 4)]))));
        Assert.Null(Assert.Single(MemoryTable.ReadSticks(SampleMemoryTable.Of(SampleMemoryTable.Bank(1), chip, other))).Maker);
    }

    [Fact]
    public void SolderedMemoryAndAModuleAreToldApart()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1),
            SampleMemoryTable.Named(1, 8192, 0x1A, 3200, "Kingston", "KVR32S22S8/8"),
            SampleMemoryTable.Named(1, 8192, 0x1A, 3200, "Samsung", "K4AAG165WA", shape: 5));
        Assert.Equal([(true, "Samsung"), (false, "Kingston")], MemoryTable.ReadSticks(table).Select(stick => (stick.IsSoldered, stick.Maker)));
    }

    [Theory]
    [InlineData(0x10)]
    [InlineData(0x17)]
    [InlineData(0x1A)]
    public void TheSerialNumberIsNeverReadEvenWhenTheTableIsWrong(int place)
    {
        const int SerialNumber = 3;
        var module = SampleMemoryTable.Named(1, 8192, 0x1A, 3200, "Corsair", "REF-123");
        module[place] = SerialNumber;
        var stick = Assert.Single(MemoryTable.ReadSticks(SampleMemoryTable.Of(SampleMemoryTable.Bank(1), module)));
        Assert.DoesNotContain("SERIAL", stick.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ADamagedTableGivesNoStrangeTextAndNeverStopsShintView()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1),
            SampleMemoryTable.Named(1, 16384, 0x22, 6000, "Corsair", "CMK32GX5M2B6000C36", realSpeed: 6000),
            SampleMemoryTable.Named(1, 2048, 0x23, 6400, "Samsung", "K3LKCKC0BM", shape: 5));
        var random = new Random(7);
        for (var turn = 0; turn < 20_000; turn++)
        {
            var broken = table[..random.Next(table.Length + 1)];
            for (var change = 0; change < 3 && broken.Length > 0; change++)
            {
                broken[random.Next(broken.Length)] = (byte)random.Next(256);
            }

            foreach (var stick in MemoryTable.ReadSticks(broken))
            {
                Assert.All($"{stick.Maker}{stick.Reference}", letter => Assert.InRange(letter, ' ', '~'));
            }
        }
    }

    [Theory]
    [InlineData("Intel Core i7-13700K", "Intel", "Core i7-13700K")]
    [InlineData("13th Gen Intel Core i7-13700K", "Intel", "13th Gen Core i7-13700K")]
    [InlineData("AMD Ryzen 7 7840U", "AMD", "Ryzen 7 7840U")]
    [InlineData("Snapdragon X Elite", "Qualcomm", "Snapdragon X Elite")]
    [InlineData("Ampere Altra", null, "Ampere Altra")]
    [InlineData(null, null, null)]
    public void TheBrandOfTheProcessorIsSplitFromItsModel(string? name, string? maker, string? model)
    {
        var processor = new ProcessorPart { Name = name };
        Assert.Equal((maker, model), (processor.Maker, processor.Model));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070", "NVIDIA")]
    [InlineData("Radeon RX 580 Series", "AMD")]
    [InlineData("Intel Arc A770", "Intel")]
    [InlineData("Some Display", null)]
    public void TheBrandOfTheChipIsKnownFromItsName(string name, string? maker) => Assert.Equal(maker, new GraphicsCard { Name = name }.ChipMaker);

    [Theory]
    [InlineData(0x1043, "ASUS")]
    [InlineData(0x1462, "MSI")]
    [InlineData(0x1458, "Gigabyte")]
    [InlineData(0x10DE, null)]
    [InlineData(0x174B, null)]
    [InlineData(0, null)]
    public void TheBrandOfTheCardIsGivenOnlyWhenItIsCertain(uint number, string? maker) => Assert.Equal(maker, Brands.CardMakerOf(number));

    [Theory]
    [InlineData("Corsair RM750x", "750", "Corsair RM750x", 750)]
    [InlineData("  be quiet! ", "", "be quiet!", null)]
    [InlineData("", "650 W", null, 650)]
    public void APowerSupplyIsWrittenByTheUser(string maker, string watts, string? keptMaker, int? keptWatts) =>
        Assert.Equal(new PowerSupplyNote(keptMaker, keptWatts), PowerSupplyNote.From(maker, watts));

    [Theory]
    [InlineData("", "")]
    [InlineData("Corsair", "beaucoup")]
    [InlineData("Corsair", "0")]
    [InlineData("Corsair", "-5")]
    [InlineData("Corsair", "9999")]
    [InlineData("A name so long that nobody would ever write it here", "")]
    public void AWrongNoteIsRefused(string maker, string watts) => Assert.Null(PowerSupplyNote.From(maker, watts));

    [AvaloniaFact]
    public void TheNoteIsMarkedCopiedKeptAndErased()
    {
        using var scene = new Scene(language: "fr");
        var components = scene.AnalyzeComponents();
        var supply = components.PowerSupply;
        Assert.DoesNotContain("Alimentation", components.Sheet, StringComparison.Ordinal);
        supply.EditCommand.Execute(null);
        supply.SaveCommand.Execute(null);
        Assert.True(supply is { IsRefused: true, IsEditing: true, HasNote: false });
        (supply.Maker, supply.Watts) = ("Corsair", "750");
        supply.SaveCommand.Execute(null);
        Assert.False(supply.IsEditing);
        Assert.Contains("Alimentation : Corsair, 750\u00A0W (ajouté par vous)", components.Sheet.Replace('\u202F', ' ').Replace("n\u00A0:", "n :", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(new PowerSupplyNote("Corsair", 750), scene.Shell.Preferences.ToSettings().PowerSupply);
        supply.EraseCommand.Execute(null);
        Assert.DoesNotContain("Alimentation", components.Sheet, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void AnUnknownBrandIsSaidAndNeverGuessed()
    {
        using var scene = new Scene(language: "fr");
        var facts = scene.AnalyzeComponents().Rows.Single(row => row.Kind == PartKind.Memory).Groups;
        Assert.Equal("Corsair", facts[1].Facts[0].Value);
        Assert.Equal("Marque non indiquée", facts[2].Facts[0].Value);
    }
}
