using ShintView.Core.Measures;

namespace ShintView.Core.Alerts;

public sealed class AlertCenter
{
    public static readonly TimeSpan Pause = TimeSpan.FromHours(1);

    private readonly Dictionary<Measure, AlertLevel> _levels = [];
    private readonly Dictionary<(Measure, AlertLevel), DateTime> _announced = [];

    public Diagnosis? Check(Verdict verdict, DateTime now, bool isQuiet)
    {
        Diagnosis? alert = null;
        foreach (var measure in Enum.GetValues<Measure>())
        {
            var level = verdict.LevelOf(measure);
            var isRising = level > _levels.GetValueOrDefault(measure);
            _levels[measure] = level;
            if (!isRising || isQuiet || WasAnnounced(measure, level, now))
            {
                continue;
            }

            _announced[(measure, level)] = now;
            var diagnosis = verdict.All.First(item => item.Cause == measure);
            alert = alert is null || diagnosis.Level > alert.Level ? diagnosis : alert;
        }

        return alert;
    }

    private bool WasAnnounced(Measure measure, AlertLevel level, DateTime now) =>
        _announced.TryGetValue((measure, level), out var last) && now - last < Pause;
}
