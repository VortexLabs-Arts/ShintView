namespace ShintView.Core.Widgets;

public enum PieceValue
{
    Processor,
    Memory,
    Graphics,
    Disk,
    Network,
    Clock,
    Program,
    Decoration,
}

public enum PieceLook
{
    Number,
    BigNumber,
    ThinBar,
    ThickBar,
    Ring,
    HalfRing,
    Curve,
    FilledCurve,
    Blocks,
    Speeds,
    BigSpeed,
    SpeedCurve,
    SpeedBars,
    Time,
    TimeAndDate,
    Dial,
    Calendar,
    ProgramName,
    ProgramCard,
    ProgramBar,
    Title,
    SmallText,
    Icon,
    Separator,
    Picture,
}

[Flags]
public enum PieceSettings
{
    None = 0,
    Name = 1,
    OwnName = 2,
    Percent = 4,
    Words = 8,
    Letters = 16,
    Icon = 32,
    Drawing = 64,
    Thickness = 128,
    State = 256,
    Picture = 512,
}

public sealed record Span(int Minimum, int Usual, int Maximum)
{
    public int Fit(int value) => Math.Clamp(value, Minimum, Maximum);
}

public static class Catalogue
{
    public const double CellWidth = 16;
    public const double CellHeight = 8;
    public const double Gap = 8;
    public const double SmallestLetters = 11;
    public const double NameHeight = 18;

    private const PieceSettings Header =
        PieceSettings.Name | PieceSettings.OwnName | PieceSettings.Percent | PieceSettings.Letters | PieceSettings.Icon | PieceSettings.Drawing | PieceSettings.State;

    private static readonly PieceLook[] Percents =
    [
        PieceLook.Number, PieceLook.BigNumber, PieceLook.ThinBar, PieceLook.ThickBar, PieceLook.Ring,
        PieceLook.HalfRing, PieceLook.Curve, PieceLook.FilledCurve, PieceLook.Blocks,
    ];

    private static readonly PieceLook[] Network = [PieceLook.Speeds, PieceLook.BigSpeed, PieceLook.SpeedCurve, PieceLook.SpeedBars];
    private static readonly PieceLook[] Clock = [PieceLook.Time, PieceLook.TimeAndDate, PieceLook.Dial, PieceLook.Calendar];
    private static readonly PieceLook[] Program = [PieceLook.ProgramName, PieceLook.ProgramCard, PieceLook.ProgramBar];

    private static readonly PieceLook[] Decoration =
        [PieceLook.Title, PieceLook.SmallText, PieceLook.Icon, PieceLook.Separator, PieceLook.Picture];

    public static IReadOnlyList<PieceLook> LooksOf(PieceValue value) => value switch
    {
        PieceValue.Network => Network,
        PieceValue.Clock => Clock,
        PieceValue.Program => Program,
        PieceValue.Decoration => Decoration,
        _ => Percents,
    };

    public static PieceSettings SettingsOf(PieceLook look) => look switch
    {
        PieceLook.Number or PieceLook.BigNumber => Header & ~(PieceSettings.Percent | PieceSettings.Drawing),
        PieceLook.ThinBar or PieceLook.Curve or PieceLook.Ring or PieceLook.HalfRing => Header | PieceSettings.Thickness,
        PieceLook.ThickBar or PieceLook.FilledCurve or PieceLook.Blocks => Header,
        PieceLook.Speeds => PieceSettings.Name | PieceSettings.Letters,
        PieceLook.BigSpeed => PieceSettings.Name | PieceSettings.OwnName | PieceSettings.Letters | PieceSettings.Icon,
        PieceLook.SpeedCurve or PieceLook.SpeedBars => PieceSettings.Letters | PieceSettings.Drawing,
        PieceLook.Time or PieceLook.TimeAndDate or PieceLook.ProgramCard => PieceSettings.Letters,
        PieceLook.Dial => PieceSettings.Drawing | PieceSettings.Thickness,
        PieceLook.Calendar => PieceSettings.Letters | PieceSettings.Drawing,
        PieceLook.ProgramName => PieceSettings.Letters | PieceSettings.Drawing,
        PieceLook.ProgramBar => PieceSettings.Percent | PieceSettings.Letters | PieceSettings.Drawing | PieceSettings.Thickness,
        PieceLook.Title or PieceLook.SmallText => PieceSettings.Words | PieceSettings.Letters,
        PieceLook.Icon => PieceSettings.Icon | PieceSettings.Drawing | PieceSettings.Thickness,
        PieceLook.Separator => PieceSettings.Drawing | PieceSettings.Thickness,
        _ => PieceSettings.Picture,
    };

    public static bool HasFixedShape(PieceLook look) =>
        look is PieceLook.Ring or PieceLook.HalfRing or PieceLook.Dial or PieceLook.Calendar or PieceLook.Icon or PieceLook.Separator;

    public static bool Stretches(PieceLook look) => !HasFixedShape(look) || look == PieceLook.Separator;

    public static PieceIcon IconOf(PieceValue value) => value switch
    {
        PieceValue.Decoration => PieceIcon.Star,
        _ => (PieceIcon)(int)value,
    };

    public static WidgetPiece Create(PieceValue value, PieceLook look)
    {
        var piece = new WidgetPiece
        {
            Value = value,
            Look = look,
            Icon = look == PieceLook.Icon ? PieceIcon.Star : null,
            Thickness = look is PieceLook.Separator ? PieceThickness.Thin : PieceThickness.Medium,
            IsBold = look is not PieceLook.SmallText,
        };
        var wide = piece with { Columns = ColumnsOf(piece).Usual };
        return wide with { Rows = RowsOf(wide).Usual };
    }

    public static WidgetPiece With(this WidgetPiece piece, PieceLook look)
    {
        var usual = Create(piece.Value, look);
        var settings = SettingsOf(look);
        var changed = piece with
        {
            Look = look,
            Columns = Stretches(look) && Stretches(piece.Look) ? piece.Columns : usual.Columns,
            Rows = usual.Rows,
            Icon = settings.HasFlag(PieceSettings.Icon) ? piece.Icon ?? usual.Icon : null,
            Picture = settings.HasFlag(PieceSettings.Picture) ? piece.Picture : null,
            Text = settings.HasFlag(PieceSettings.Words) || settings.HasFlag(PieceSettings.OwnName) ? piece.Text : "",
        };
        return changed.Fit();
    }

    public static WidgetPiece With(this WidgetPiece piece, PieceValue value)
    {
        var changed = piece with { Value = value, Text = "", Icon = piece.Icon == IconOf(piece.Value) ? IconOf(value) : piece.Icon };
        return LooksOf(value).Contains(piece.Look) ? changed.Fit() : changed.With(LooksOf(value)[0]);
    }

    public static Span ColumnsOf(WidgetPiece piece)
    {
        var span = piece.Look switch
        {
            PieceLook.Number => new Span(5, 12, 30),
            PieceLook.BigNumber => new Span(6, 10, 24),
            PieceLook.ThinBar or PieceLook.ThickBar or PieceLook.Curve or PieceLook.Blocks => new Span(6, 14, 30),
            PieceLook.Ring => new Span(5, 6, 16),
            PieceLook.HalfRing => new Span(6, 8, 16),
            PieceLook.FilledCurve => new Span(7, 14, 30),
            PieceLook.Speeds => new Span(piece.ShowsName ? 10 : 7, 12, 24),
            PieceLook.BigSpeed => new Span(8, 11, 24),
            PieceLook.SpeedCurve => new Span(13, 15, 30),
            PieceLook.SpeedBars => new Span(12, 16, 30),
            PieceLook.Time => new Span(5, 9, 24),
            PieceLook.TimeAndDate => new Span(8, 11, 24),
            PieceLook.Dial => new Span(5, 6, 16),
            PieceLook.Calendar => new Span(5, 6, 12),
            PieceLook.ProgramName => new Span(8, 13, 30),
            PieceLook.ProgramCard => new Span(11, 14, 30),
            PieceLook.ProgramBar => new Span(9, 14, 30),
            PieceLook.Title or PieceLook.SmallText => new Span(3, 10, 30),
            PieceLook.Icon => new Span(2, 3, 10),
            PieceLook.Separator => new Span(2, 14, 30),
            _ => new Span(3, 6, 30),
        };
        var minimum = Math.Clamp((int)Math.Ceiling((WidthNeededBy(piece) + Gap) / CellWidth), span.Minimum, span.Maximum);
        return new Span(minimum, Math.Max(minimum, span.Usual), span.Maximum);
    }

    public static Span RowsOf(WidgetPiece piece)
    {
        var width = (piece.Columns * CellWidth) - Gap;
        var name = piece.ShowsName ? NameHeight : 0;
        return piece.Look switch
        {
            PieceLook.Number => new Span(3, 4, 8),
            PieceLook.BigNumber => new Span(piece.ShowsName || piece.FollowsState || piece.Icon is not null ? 6 : 4, 10, 20),
            PieceLook.ThinBar => new Span(4, 5, 8),
            PieceLook.ThickBar => new Span(piece.ShowsName || piece.ShowsPercent || piece.Icon is not null ? 5 : 4, 6, 10),
            PieceLook.Ring => Exactly(width + name),
            PieceLook.HalfRing => Exactly((width * 0.57) + name),
            PieceLook.Curve => new Span(6, 8, 20),
            PieceLook.FilledCurve => new Span(8, 10, 24),
            PieceLook.Blocks => new Span(4, 5, 10),
            PieceLook.Speeds => new Span(5, 6, 12),
            PieceLook.BigSpeed => new Span(piece.ShowsName || piece.Icon is not null ? 6 : 4, 9, 18),
            PieceLook.SpeedCurve => new Span(7, 10, 24),
            PieceLook.SpeedBars => new Span(6, 8, 20),
            PieceLook.Time => new Span(4, 6, 16),
            PieceLook.TimeAndDate => new Span(6, 9, 20),
            PieceLook.Dial or PieceLook.Icon or PieceLook.Calendar => Exactly(width),
            PieceLook.ProgramName => new Span(4, 5, 8),
            PieceLook.ProgramCard => new Span(8, 8, 14),
            PieceLook.ProgramBar => new Span(4, 5, 8),
            PieceLook.Title => new Span(3, 4, 10),
            PieceLook.SmallText => new Span(3, 3, 6),
            PieceLook.Separator => new Span(2, 2, 2),
            _ => new Span(4, 11, 40),
        };
    }

    private static Span Exactly(double height)
    {
        var rows = (int)Math.Ceiling((height + Gap) / CellHeight);
        return new Span(rows, rows, rows);
    }

    private static double WidthNeededBy(WidgetPiece piece)
    {
        const double usualName = 72;
        const double picture = 18;
        const double number = 44;
        var settings = SettingsOf(piece.Look);
        if (settings.HasFlag(PieceSettings.Words))
        {
            return piece.Text.Length == 0 ? usualName : WidthOf(piece.Text) * SmallestLetters;
        }

        var name = settings.HasFlag(PieceSettings.Name | PieceSettings.OwnName) && piece.ShowsName
            ? Math.Max(piece.Text.Length == 0 ? usualName : 0, WidthOf(piece.Text) * SmallestLetters)
            : 0;
        return piece.Look switch
        {
            PieceLook.Ring or PieceLook.HalfRing => name,
            PieceLook.BigNumber or PieceLook.BigSpeed => name + (picture * 2),
            PieceLook.Number or PieceLook.ThinBar or PieceLook.ThickBar or PieceLook.Curve
                or PieceLook.FilledCurve or PieceLook.Blocks =>
                name + (piece.Icon is null ? 0 : picture) + (piece.FollowsState ? picture : 0)
                + (piece.ShowsPercent || piece.Look == PieceLook.Number ? number : 0),
            _ => 0,
        };
    }

    private static double WidthOf(string text) => 1.06 * text.Sum(letter => letter switch
    {
        >= '\uD800' and <= '\uDFFF' => 0.75,
        >= '\u0530' => 1.2,
        'm' or 'w' or 'M' or 'W' or '@' or '%' or '&' or 'Œ' or 'œ' or 'Æ' or 'æ' or '—' or '…' => 1.05,
        _ when char.IsUpper(letter) => 0.8,
        _ => 0.65,
    });
}
