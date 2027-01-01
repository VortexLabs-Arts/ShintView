using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed record Slowdown(DateTime Start, TimeSpan Duration, Measure Cause, AlertLevel Level, IReadOnlyList<string> Programs)
{
    public bool IsOngoing { get; init; }
}

public sealed record RecentPast(DateTime WatchedSince, IReadOnlyList<Slowdown> Slowdowns);
