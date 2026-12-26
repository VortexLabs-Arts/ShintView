using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed class RuleEngine
{
    private const double ClearShareOfMemory = 0.2;
    private const double ClearShareOfProcessor = 0.4;

    private static readonly TimeSpan BusyMoment = TimeSpan.FromSeconds(10);
    private static readonly Measure[] Urgency = [Measure.Processor, Measure.Memory, Measure.Disk];

    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi",
    };

    private IReadOnlyList<MeasureThresholds> _thresholds = [];
    private Dictionary<Measure, LevelTracker> _trackers = [];

    public static IReadOnlyList<string> Messages { get; } =
    [
        "fine",
        "fine.busy",
        .. Combine("memory", ["watch", "high", "critical"], ["program", "browser", "many", "unknown"]),
        .. Combine("processor", ["high", "critical"], ["program", "windows", "many", "unknown"]),
        "disk.watch",
        "disk.high",
        "disk.critical",
    ];

    public Verdict Judge(
        SystemSnapshot snapshot, IReadOnlyList<ProgramUsage> programs, IReadOnlyList<MeasureThresholds> thresholds)
    {
        if (!ReferenceEquals(thresholds, _thresholds))
        {
            _thresholds = thresholds;
            _trackers = thresholds.ToDictionary(value => value.Measure, value => new LevelTracker(value));
        }

        foreach (var (measure, tracker) in _trackers)
        {
            tracker.Update(snapshot.Time, snapshot.PercentOf(measure));
        }

        var all = Urgency
            .Where(measure => _trackers[measure].Level != AlertLevel.Calm)
            .Select(measure => Describe(measure, snapshot, programs))
            .OrderByDescending(diagnosis => diagnosis.Level)
            .ToArray();
        return new Verdict(all.Length > 0 ? all[0] : Calm(snapshot, programs), all);
    }

    private static IEnumerable<string> Combine(string measure, string[] levels, string[] causes) =>
        levels.SelectMany(level => causes.Select(cause => $"{measure}.{level}.{cause}"));

    private static string NameOf(AlertLevel level) => level switch
    {
        AlertLevel.Watch => "watch",
        AlertLevel.High => "high",
        _ => "critical",
    };

    private static string FileNameOf(string path)
    {
        var name = path[(path.LastIndexOf('\\') + 1)..];
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    private static (string Cause, ProgramUsage? Program) MemoryCulprit(
        SystemSnapshot snapshot, IReadOnlyList<ProgramUsage> programs)
    {
        var largest = programs.Where(program => program.Lock == ProgramLock.None).MaxBy(program => program.MemoryBytes);
        if (largest is null || largest.MemoryBytes < ClearShareOfMemory * snapshot.MemoryTotal)
        {
            return ("many", largest);
        }

        return (Browsers.Contains(FileNameOf(largest.Id)) ? "browser" : "program", largest);
    }

    private static (string Cause, ProgramUsage? Program) ProcessorCulprit(
        SystemSnapshot snapshot, IReadOnlyList<ProgramUsage> programs)
    {
        var busiest = programs.MaxBy(program => program.ProcessorPercent);
        if (busiest is null || busiest.ProcessorPercent < ClearShareOfProcessor * snapshot.ProcessorPercent)
        {
            return ("many", busiest);
        }

        return (busiest.Lock == ProgramLock.Windows ? "windows" : "program", busiest);
    }

    private Diagnosis Calm(SystemSnapshot snapshot, IReadOnlyList<ProgramUsage> programs)
    {
        var isBusy = _trackers[Measure.Processor].Since is { } since && snapshot.Time - since >= BusyMoment;
        return isBusy && ProcessorCulprit(snapshot, programs) is { Cause: "program", Program: { } program }
            ? new Diagnosis(AlertLevel.Calm, Measure.Processor, "fine.busy", program)
            : Diagnosis.Fine;
    }

    private Diagnosis Describe(Measure measure, SystemSnapshot snapshot, IReadOnlyList<ProgramUsage> programs)
    {
        var tracker = _trackers[measure];
        var level = NameOf(tracker.Level);
        var duration = tracker.Since is { } since ? snapshot.Time - since : TimeSpan.Zero;
        if (measure == Measure.Disk)
        {
            return new Diagnosis(tracker.Level, measure, $"disk.{level}", null, duration);
        }

        var (cause, program) = measure == Measure.Memory
            ? MemoryCulprit(snapshot, programs)
            : ProcessorCulprit(snapshot, programs);
        var name = measure == Measure.Memory ? "memory" : "processor";
        return program is null
            ? new Diagnosis(tracker.Level, measure, $"{name}.{level}.unknown", null, duration)
            : new Diagnosis(tracker.Level, measure, $"{name}.{level}.{cause}", program, duration);
    }
}
