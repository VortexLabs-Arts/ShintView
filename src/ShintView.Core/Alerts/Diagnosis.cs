using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed record Diagnosis(
    AlertLevel Level,
    Measure? Cause,
    string Message,
    ProgramUsage? Program = null,
    TimeSpan Duration = default)
{
    public static Diagnosis Fine { get; } = new(AlertLevel.Calm, null, "fine");
}

public sealed record Verdict(Diagnosis Main, IReadOnlyList<Diagnosis> All)
{
    public static Verdict Fine { get; } = new(Diagnosis.Fine, []);

    public static Verdict Of(Diagnosis diagnosis) => new(diagnosis, [diagnosis]);

    public AlertLevel LevelOf(Measure measure) =>
        All.FirstOrDefault(diagnosis => diagnosis.Cause == measure)?.Level ?? AlertLevel.Calm;
}
