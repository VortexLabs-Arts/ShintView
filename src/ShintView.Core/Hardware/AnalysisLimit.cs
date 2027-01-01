namespace ShintView.Core.Hardware;

public sealed class AnalysisLimit(TimeProvider clock)
{
    public const int MostPerPeriod = 5;
    public static readonly TimeSpan Period = TimeSpan.FromMinutes(1);

    private readonly Queue<long> _starts = [];

    public bool TryStart()
    {
        while (_starts.TryPeek(out var first) && clock.GetElapsedTime(first) >= Period)
        {
            _starts.Dequeue();
        }

        if (_starts.Count == MostPerPeriod)
        {
            return false;
        }

        _starts.Enqueue(clock.GetTimestamp());
        return true;
    }
}
