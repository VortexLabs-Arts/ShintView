using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record WidgetExample(SystemSnapshot Snapshot, Verdict Verdict, IReadOnlyList<SystemSnapshot> History)
{
    private const long Gigabyte = 1L << 30;
    private const double Megabyte = 1 << 20;
    private const int Seconds = 60;

    private static readonly DateTime Moment = new(2026, 3, 12, 10, 9, 0);

    public static WidgetExample Calm { get; } = Build(_ => 1, new Percents(23, 44, 8, 44), Verdict.Fine);

    public static WidgetExample High { get; } = Build(
        _ => 1, new Percents(23, 84, 8, 44), Verdict.Of(new Diagnosis(AlertLevel.High, Measure.Memory, "memory.high.many")));

    public static ProgramUsage Program { get; } =
        new("example", "Google Chrome", ProgramLock.None, [new ProcessUsage("chrome", 12, 3 * Gigabyte, 0)]);

    public static WidgetExample At(AlertLevel level, IReadOnlyList<MeasureThresholds> thresholds, LevelLimits? limits)
    {
        return level == AlertLevel.Calm
            ? Calm
            : Build(
                _ => 1,
                new Percents(Value(Measure.Processor), Value(Measure.Memory), Value(Measure.Graphics), Value(Measure.Disk)),
                VerdictOf(_ => level));

        double Value(Measure measure)
        {
            var bounds = limits
                ?? (thresholds.FirstOrDefault(threshold => threshold.Measure == measure) is { Watch: { } watch } known
                    ? new LevelLimits((int)watch.Percent, (int)known.High.Percent, (int)known.Critical.Percent)
                    : LevelLimits.Usual);
            var next = level == AlertLevel.Critical ? 100 : bounds.Of(level + 1);
            return (bounds.Of(level) + next) / 2;
        }
    }

    public static WidgetExample Simulated(double percent, IReadOnlyList<MeasureThresholds> thresholds) => Build(
        _ => 1,
        new Percents(percent, percent, percent, percent),
        VerdictOf(measure => thresholds.FirstOrDefault(threshold => threshold.Measure == measure)?.LevelOf(percent) ?? AlertLevel.Calm));

    public static WidgetExample Moving(double time)
    {
        return Build(ago => Wave(time - (ago * 0.12)), new Percents(100, 86, 92, 78), Verdict.Fine, Moment.AddMinutes(time * 2));

        static double Wave(double at) => 0.42 + (0.2 * Math.Sin(at * 1.1)) + (0.06 * Math.Sin((at * 2.7) + 1));
    }

    public void ShowIn(WidgetViewModel widget) => widget.Show(Snapshot, Verdict, Program, History);

    private static Verdict VerdictOf(Func<Measure, AlertLevel> levelOf)
    {
        Diagnosis[] all = [.. Enum.GetValues<Measure>()
            .Where(measure => levelOf(measure) != AlertLevel.Calm)
            .Select(measure => new Diagnosis(levelOf(measure), measure, "fine"))];
        return new Verdict(all.Length > 0 ? all[0] : Diagnosis.Fine, all);
    }

    private static WidgetExample Build(Func<double, double> strengthAt, Percents percents, Verdict verdict, DateTime? time = null)
    {
        var isStill = time is null;
        return new WidgetExample(At(0), verdict, [.. Enumerable.Range(1, Seconds).Select(second => At(Seconds - second))]);

        SystemSnapshot At(int ago)
        {
            var past = ago / (double)Seconds;
            var strength = strengthAt(ago);
            var rise = isStill ? 0.5 + (0.5 * Math.Pow(1 - past, 3)) : 1;
            var wave = isStill ? past * ((6 * Math.Sin(ago * 0.7)) + (4 * Math.Sin(ago * 1.9)) + 8) : 0;
            var traffic = isStill ? 0.55 + (0.3 * Math.Sin(ago * 0.55)) + (0.15 * Math.Sin(ago * 1.7)) : strength;
            return new SystemSnapshot(
                time ?? Moment,
                Math.Clamp((percents.Processor * strength * rise) + wave, 1, 100),
                (long)(16 * Gigabyte * percents.Memory * strength * (isStill ? 1 - (0.3 * past) : 1) / 100),
                16 * Gigabyte,
                Math.Clamp((percents.Graphics * strength * rise) + (wave / 2), 1, 100),
                "C:",
                (long)(476 * Gigabyte * percents.Disk * strength / 100),
                476 * Gigabyte,
                24.6 * Megabyte * traffic,
                3.2 * Megabyte * (1.1 - traffic));
        }
    }

    private sealed record Percents(double Processor, double Memory, double Graphics, double Disk);
}
