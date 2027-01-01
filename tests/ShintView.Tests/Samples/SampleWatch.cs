namespace ShintView.Tests.Samples;

public sealed class SampleWatch : TimeProvider
{
    private readonly List<SampleAlarm> _alarms = [];
    private TimeSpan _elapsed;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 3, 14, 15, 42, 0, TimeSpan.Zero) + _elapsed;

    public override long GetTimestamp() => _elapsed.Ticks;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var alarm = new SampleAlarm(this, () => callback(state));
        alarm.Change(dueTime, period);
        return alarm;
    }

    public void Advance(TimeSpan time)
    {
        _elapsed += time;
        foreach (var alarm in _alarms.Where(alarm => alarm.Due <= _elapsed).ToArray())
        {
            _alarms.Remove(alarm);
            alarm.Ring();
        }
    }

    private sealed class SampleAlarm(SampleWatch watch, Action ring) : ITimer
    {
        public TimeSpan Due { get; private set; }

        public void Ring() => ring();

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            watch._alarms.Remove(this);
            if (dueTime != Timeout.InfiniteTimeSpan)
            {
                Due = watch._elapsed + dueTime;
                watch._alarms.Add(this);
            }

            return true;
        }

        public void Dispose() => watch._alarms.Remove(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
