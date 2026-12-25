using ShintView.Core.Hardware;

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
    public void NamesLeftEmptyByTheMakerAreNotNames(string? text) => Assert.Null(MakerText.Clean(text));

    [Theory]
    [InlineData("  PRIME   Z790-P ", "PRIME Z790-P")]
    [InlineData("21K3", "21K3")]
    [InlineData("Intel(R) Core(TM) i5-8250U", "Intel(R) Core(TM) i5-8250U")]
    public void RealNamesAreKept(string text, string expected) => Assert.Equal(expected, MakerText.Clean(text));

    [Fact]
    public void BatteryWearNeedsBothNumbers()
    {
        Assert.Equal(84, new BatteryPart { DesignedCapacity = 52_500, FullCapacity = 44_100 }.KeptPercent);
        Assert.Equal(100, new BatteryPart { DesignedCapacity = 50_000, FullCapacity = 51_000 }.KeptPercent);
        Assert.Null(new BatteryPart { FullCapacity = 44_100 }.KeptPercent);
        Assert.Null(new BatteryPart { DesignedCapacity = 0, FullCapacity = 44_100 }.KeptPercent);
    }
}
