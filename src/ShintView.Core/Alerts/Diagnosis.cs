using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed record Diagnosis(
    AlertLevel Level,
    Measure? Cause,
    string Message,
    string? Program = null,
    TimeSpan Duration = default)
{
    public static Diagnosis Fine { get; } = new(AlertLevel.Calm, null, "fine");
}
