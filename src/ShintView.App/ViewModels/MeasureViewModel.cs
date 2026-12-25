using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record MeasureViewModel(
    Measure Measure,
    string Name,
    string ShortName,
    string Value,
    string Detail,
    double Percent,
    AlertLevel Level,
    bool IsAvailable)
{
    public bool HasAlert => Level != AlertLevel.Calm;

    public string LevelText => Texts.Current[LevelKey(Level)];

    public string SpokenText => HasAlert ? $"{Name}, {Value}, {Detail}, {LevelText}" : $"{Name}, {Value}, {Detail}";

    public static string LevelKey(AlertLevel level) => level switch
    {
        AlertLevel.Calm => "level.calm",
        AlertLevel.Watch => "level.watch",
        AlertLevel.High => "level.high",
        _ => "level.critical",
    };

    public static string NameKey(Measure measure) => measure switch
    {
        Measure.Processor => "measure.processor",
        Measure.Memory => "measure.memory",
        Measure.Graphics => "measure.graphics",
        _ => "measure.disk",
    };

    public static MeasureViewModel From(
        Measure measure, SystemSnapshot snapshot, Diagnosis diagnosis, IReadOnlyList<MeasureThresholds> thresholds)
    {
        var percent = snapshot.PercentOf(measure);
        var text = Texts.Current;
        var format = Texts.Format;
        var detail = measure switch
        {
            Measure.Memory => text.Format(
                "measure.used", ("used", format.Size(snapshot.MemoryUsed)), ("total", format.Size(snapshot.MemoryTotal))),
            Measure.Disk => text.Format("measure.free", ("free", format.Size(snapshot.DiskTotal - snapshot.DiskUsed))),
            Measure.Graphics when percent is null => text["measure.unavailable.reason"],
            _ => text[percent switch { < 25 => "measure.use.light", < 75 => "measure.use.medium", _ => "measure.use.heavy" }],
        };

        return new MeasureViewModel(
            measure,
            text.Format(NameKey(measure), ("disk", snapshot.DiskName)),
            text.Format($"{NameKey(measure)}.short", ("disk", snapshot.DiskName)),
            percent is { } value ? format.Percent(value) : text["measure.unavailable"],
            detail,
            percent ?? 0,
            LevelOf(measure, percent, diagnosis, thresholds),
            percent is not null);
    }

    private static AlertLevel LevelOf(
        Measure measure, double? percent, Diagnosis diagnosis, IReadOnlyList<MeasureThresholds> thresholds)
    {
        if (diagnosis.Cause == measure)
        {
            return diagnosis.Level;
        }

        var isInstant = measure == Measure.Disk;
        return isInstant && percent is { } value
            ? thresholds.First(threshold => threshold.Measure == measure).LevelOf(value)
            : AlertLevel.Calm;
    }
}
