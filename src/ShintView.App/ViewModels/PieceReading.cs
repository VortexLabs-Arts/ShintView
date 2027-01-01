using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record PercentReading(
    string Name, string ShortName, double? Percent, AlertLevel Level, IReadOnlyList<double> Points, Func<double, AlertLevel> LevelOf);

public sealed record SpeedReading(double? Received, double? Sent, IReadOnlyList<double> ReceivedPoints, IReadOnlyList<double> SentPoints);

public sealed record PieceReading(IReadOnlyList<PercentReading> Percents, SpeedReading Speed, DateTime Time, ProgramUsage? Program)
{
    public PercentReading Of(Measure measure) => Percents[(int)measure];
}
