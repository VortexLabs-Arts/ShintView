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

    public static bool AreValid(IReadOnlyList<MeasureThresholds> all) =>
        all.All(value => value is { IsValid: true })
        && all.Select(value => value.Measure).SequenceEqual(Defaults.Select(value => value.Measure));

    private bool IsValid =>
        IsPossible(High)
        && IsPossible(Critical)
        && High.Percent < Critical.Percent
        && (Watch is null || (IsPossible(Watch) && Watch.Percent < High.Percent))
        && Watch is null == (Measure == Measure.Processor);

    public Threshold? Of(AlertLevel level) => level switch
    {
        AlertLevel.Watch => Watch,
        AlertLevel.High => High,
        AlertLevel.Critical => Critical,
        _ => null,
    };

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

    private static bool IsPossible(Threshold? threshold) =>
        threshold is { Percent: >= 1 and <= 100 } && threshold.Duration >= TimeSpan.Zero && threshold.Duration <= TimeSpan.FromHours(1);

    private static Threshold HalfMinute(double percent) => new(percent, TimeSpan.FromSeconds(30));
}
