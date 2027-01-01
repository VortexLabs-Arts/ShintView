namespace ShintView.App.Desktop;

public enum Front
{
    Nobody,
    ShintView,

    /// <summary>ShintView is above the others, but Windows kept the keyboard for one of them.</summary>
    ShintViewWithoutKeyboard,
    Another,
}

/// <summary>
/// Once its question is closed, Windows may put another window in front, even after ShintView is back.
/// Until the end of the analysis, ShintView comes back each time, unless the user chose the other window.
/// </summary>
public sealed class FrontKeeper
{
    public static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(100);

    private const int MostReturns = 10;
    private static readonly TimeSpan Calm = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AfterTheEnd = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ClockStep = TimeSpan.FromMilliseconds(30);

    private (nint Window, int X, int Y)? _pointed;
    private TimeSpan _lastLook;
    private TimeSpan? _calmSince;
    private TimeSpan? _end;
    private bool _hasSettled;
    private bool _isChosen;
    private bool _hasEnded;
    private Front _front;
    private int _returns;

    public bool IsOver => _isChosen || (_hasEnded && _front != Front.ShintViewWithoutKeyboard);

    public bool MustReturn(Front front, bool isAnalyzing, TimeSpan now, TimeSpan sinceLastInput)
    {
        _front = front;
        if (front is Front.ShintView or Front.ShintViewWithoutKeyboard)
        {
            _calmSince ??= now;
            _hasSettled |= now - _calmSince >= Calm;
        }
        else
        {
            _calmSince = null;
        }

        _end = isAnalyzing ? null : front == Front.Nobody ? now + AfterTheEnd : _end ?? now + AfterTheEnd;

        _isChosen |= front == Front.Another && _hasSettled && sinceLastInput < Calm;
        _hasEnded |= _returns >= MostReturns || now >= _end;
        if (_isChosen || _hasEnded || front != Front.Another)
        {
            return false;
        }

        _returns++;
        return true;
    }

    /// <summary>
    /// Windows may keep the keyboard for the window beneath ShintView, and then leaves it there even when it is clicked.
    /// Something pressed while the mouse rests over that window means that the user chose it.
    /// </summary>
    public bool MustYield((nint Window, int X, int Y)? pointed, TimeSpan now, TimeSpan sinceLastInput)
    {
        var isPressed = pointed is not null && pointed == _pointed && now - sinceLastInput > _lastLook + ClockStep;
        (_pointed, _lastLook) = (pointed, now);
        if (_isChosen || !_hasSettled || !isPressed)
        {
            return false;
        }

        _isChosen = true;
        return true;
    }
}
