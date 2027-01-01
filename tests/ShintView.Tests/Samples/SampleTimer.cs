namespace ShintView.Tests.Samples;

public sealed class SampleTimer : TimeProvider
{
    private TimerCallback? _callback;
    private object? _state;

    public TimeSpan Delay { get; private set; }

    public DateTimeOffset Now { get; set; } = new(2026, 3, 14, 15, 42, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        (_callback, _state, Delay) = (callback, state, dueTime);
        return new Timer(_ => { }, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Fire() => _callback!(_state);
}
