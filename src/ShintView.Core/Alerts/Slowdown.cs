using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed record Slowdown(DateTime Start, TimeSpan Duration, Measure Cause, AlertLevel Level, IReadOnlyList<string> Programs)
{
    public bool IsOngoing { get; init; }

    /// <summary>How much of the whole PC the first program used on average, from 0 to 1.</summary>
    public double TopShare { get; init; }
}

public sealed record RecentPast(DateTime WatchedSince, IReadOnlyList<Slowdown> Slowdowns);
