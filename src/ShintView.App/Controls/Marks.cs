using Avalonia;
using Avalonia.Media;
using ShintView.Core.Alerts;

namespace ShintView.App.Controls;

public enum Tone
{
    Letters,
    Drawing,
    OnDrawing,
}

public abstract record Mark(Rect Area);

public sealed record LettersMark(Rect Area, string Text, double Size, Typeface Face, Tone Tone, AlertLevel Level, double? FilledUntil = null) : Mark(Area);

public sealed record IconMark(Rect Area, string Key, Tone Tone, AlertLevel Level, double Thickness = 1.75, double? FilledUntil = null) : Mark(Area);

public sealed record BarMark(Rect Area, double Share, double Rounding, AlertLevel Level) : Mark(Area);

public sealed record RingMark(Rect Area, double Share, double Thickness, bool IsHalf, AlertLevel Level) : Mark(Area);

public sealed record BlocksMark(Rect Area, int Lit, AlertLevel Level) : Mark(Area)
{
    public const int Count = 10;
}

public sealed record CurveMark(Rect Area, IReadOnlyList<double> Points, double Thickness, bool IsFilled, Func<double, AlertLevel> LevelOf) : Mark(Area);

public sealed record MirrorMark(Rect Area, IReadOnlyList<double> Up, IReadOnlyList<double> Down) : Mark(Area);

public sealed record DialMark(Rect Area, TimeSpan Time, double Thickness) : Mark(Area);

public sealed record SheetMark(Rect Area, double BandHeight) : Mark(Area);

public sealed record PlainMark(Rect Area, double Rounding, bool IsSoft) : Mark(Area);

public sealed record PictureMark(Rect Area, byte[]? Picture) : Mark(Area);
