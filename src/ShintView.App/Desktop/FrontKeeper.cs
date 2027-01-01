namespace ShintView.App.Desktop;

public enum Front
{
    Nobody,
    ShintView,
    Another,
}

/// <summary>
/// Once its question is closed, Windows may put another window in front, even after ShintView is back.
/// Until the end of the reading, ShintView comes back each time, unless the user chose the other window.
/// </summary>
public sealed class FrontKeeper
{
    public static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(100);

    private const int MostReturns = 10;
    private static readonly TimeSpan Calm = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AfterTheEnd = TimeSpan.FromSeconds(2);

    private TimeSpan? _calmSince;
    private TimeSpan? _end;
    private bool _hasSettled;
    private int _returns;

    public bool IsOver { get; private set; }

    public void EndSoon(TimeSpan now) => _end ??= now + AfterTheEnd;

    public bool MustReturn(Front front, TimeSpan now, TimeSpan sinceLastInput)
    {
        if (front == Front.ShintView)
        {
            _calmSince ??= now;
            _hasSettled |= now - _calmSince >= Calm;
        }
        else
        {
            _calmSince = null;
        }

        if (front == Front.Nobody && _end is not null)
        {
            _end = now + AfterTheEnd;
        }

        var isChosen = front == Front.Another && _hasSettled && sinceLastInput < Calm;
        IsOver |= isChosen || _returns >= MostReturns || now >= _end;
        if (IsOver || front != Front.Another)
        {
            return false;
        }

        _returns++;
        return true;
    }
}
