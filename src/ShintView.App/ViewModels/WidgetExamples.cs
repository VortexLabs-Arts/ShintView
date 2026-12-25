using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record WidgetExample(SystemSnapshot Snapshot, Verdict Verdict, IReadOnlyList<SystemSnapshot> History)
{
    private const long Gigabyte = 1L << 30;

    public static WidgetExample Calm { get; } = Build(23, 0.44, 0.44, Verdict.Fine);

    public static WidgetExample Watch { get; } =
        Build(18, 0.47, 0.83, Verdict.Of(new Diagnosis(AlertLevel.Watch, Measure.Disk, "disk.watch")));

    public static WidgetExample High { get; } =
        Build(23, 0.84, 0.44, Verdict.Of(new Diagnosis(AlertLevel.High, Measure.Memory, "memory.high.many")));

    public static WidgetExample Critical { get; } =
        Build(98, 0.62, 0.44, Verdict.Of(new Diagnosis(AlertLevel.Critical, Measure.Processor, "processor.critical.many")));

    public static IReadOnlyList<WidgetExample> All { get; } = [Calm, Watch, High, Critical];

    public static ProgramUsage Program { get; } = new("example", "Google Chrome", ProgramLock.None, []);

    public void ShowIn(WidgetViewModel widget) => widget.Show(Snapshot, Verdict, Program, History);

    private static WidgetExample Build(double processor, double memoryShare, double diskShare, Verdict verdict)
    {
        const int seconds = 60;
        var last = At(processor, memoryShare);
        return new WidgetExample(last, verdict, [.. Enumerable.Range(1, seconds).Select(second =>
        {
            var progress = second / (double)seconds;
            var rise = 0.5 + (0.5 * Math.Pow(progress, 3));
            var wave = (1 - progress) * ((6 * Math.Sin(second * 0.7)) + (4 * Math.Sin(second * 1.9)));
            return At(Math.Clamp((processor * rise) + wave + (8 * (1 - progress)), 1, 100), memoryShare * (0.7 + (0.3 * progress)));
        })]);

        SystemSnapshot At(double percent, double share) => new(
            default, percent, (long)(16 * Gigabyte * share), 16 * Gigabyte, 8, "C:", (long)(476 * Gigabyte * diskShare), 476 * Gigabyte);
    }
}
