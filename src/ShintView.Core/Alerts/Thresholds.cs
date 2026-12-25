using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed record Threshold(double Percent, TimeSpan Duration);

public sealed record MeasureThresholds(Measure Measure, Threshold? Watch, Threshold High, Threshold Critical)
{
    public static IReadOnlyList<MeasureThresholds> Defaults { get; } =
    [
        new(Measure.Memory, HalfMinute(70), HalfMinute(80), HalfMinute(90)),
        new(Measure.Disk, new(80, TimeSpan.Zero), new(90, TimeSpan.Zero), new(95, TimeSpan.Zero)),
        new(Measure.Processor, null, new(90, TimeSpan.FromMinutes(5)), new(98, TimeSpan.FromMinutes(10))),
    ];

    public AlertLevel LevelOf(double percent)
    {
        if (percent >= Critical.Percent)
        {
            return AlertLevel.Critical;
        }

        if (percent >= High.Percent)
        {
            return AlertLevel.High;
        }

        return Watch is not null && percent >= Watch.Percent ? AlertLevel.Watch : AlertLevel.Calm;
    }

    private static Threshold HalfMinute(double percent) => new(percent, TimeSpan.FromSeconds(30));
}
