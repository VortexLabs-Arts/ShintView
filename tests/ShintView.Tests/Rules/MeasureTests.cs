using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class MeasureTests
{
    [Theory]
    [InlineData(Measure.Memory, 69.9, AlertLevel.Calm)]
    [InlineData(Measure.Memory, 70, AlertLevel.Watch)]
    [InlineData(Measure.Memory, 80, AlertLevel.High)]
    [InlineData(Measure.Memory, 90, AlertLevel.Critical)]
    [InlineData(Measure.Disk, 79.9, AlertLevel.Calm)]
    [InlineData(Measure.Disk, 80, AlertLevel.Watch)]
    [InlineData(Measure.Disk, 90, AlertLevel.High)]
    [InlineData(Measure.Disk, 95, AlertLevel.Critical)]
    [InlineData(Measure.Processor, 89.9, AlertLevel.Calm)]
    [InlineData(Measure.Processor, 90, AlertLevel.High)]
    [InlineData(Measure.Processor, 98, AlertLevel.Critical)]
    public void LevelsStartAtTheRequestedValues(Measure measure, double percent, AlertLevel expected) =>
        Assert.Equal(expected, MeasureThresholds.Defaults.Single(value => value.Measure == measure).LevelOf(percent));

    [Fact]
    public void AMissingGraphicsCardIsNeverZero() =>
        Assert.Null(SamplePc.Critical.Snapshot.PercentOf(Measure.Graphics));

    [Fact]
    public void TheProgramThatSlowsThePcComesFirst()
    {
        Assert.Equal("HandBrake", First(SamplePc.Critical));
        Assert.Equal("Google Chrome", First(SamplePc.High));
    }

    private static string First(SampleState state) =>
        ProgramRanking.Greediest(state.Programs, state.Snapshot.MemoryTotal, 5)[0].Name;
}
