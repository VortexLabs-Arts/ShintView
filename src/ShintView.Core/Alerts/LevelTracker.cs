namespace ShintView.Core.Alerts;

public sealed class LevelTracker(MeasureThresholds thresholds)
{
    public const double Margin = 5;

    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(10);
    private static readonly AlertLevel[] Rising = [AlertLevel.Critical, AlertLevel.High, AlertLevel.Watch];

    private readonly Dictionary<AlertLevel, Climb> _climbs = [];
    private DateTime _last;

    public AlertLevel Level { get; private set; }

    public DateTime? Since => _climbs.Count > 0 ? _climbs.Values.Min(climb => climb.Start) : null;

    public void Update(DateTime now, double? percent)
    {
        if (now - _last > LongestGap || now < _last)
        {
            _climbs.Clear();
        }

        _last = now;
        if (percent is not { } value)
        {
            _climbs.Clear();
            Level = AlertLevel.Calm;
            return;
        }

        var risen = Risen(now, value);
        var fallen = Fallen(value);
        Level = risen > fallen ? risen : fallen;
    }

    private AlertLevel Fallen(double value) => Rising.FirstOrDefault(level =>
        level <= Level && thresholds.Of(level) is { } threshold && value >= threshold.Percent - Margin);

    private AlertLevel Risen(DateTime now, double value)
    {
        var reached = AlertLevel.Calm;
        foreach (var level in Rising)
        {
            if (thresholds.Of(level) is not { } threshold)
            {
                continue;
            }

            if (value < threshold.Percent - Margin)
            {
                _climbs.Remove(level);
                continue;
            }

            if (!_climbs.TryGetValue(level, out var climb))
            {
                if (value < threshold.Percent)
                {
                    continue;
                }

                climb = new Climb(now);
                _climbs[level] = climb;
            }

            climb.Add(value);
            if (reached < level && now - climb.Start >= threshold.Duration && climb.Average >= threshold.Percent)
            {
                reached = level;
            }
        }

        return reached;
    }

    private sealed class Climb(DateTime start)
    {
        private double _sum;
        private int _count;

        public DateTime Start { get; } = start;

        public double Average => _sum / _count;

        public void Add(double value)
        {
            _sum += value;
            _count++;
        }
    }
}
