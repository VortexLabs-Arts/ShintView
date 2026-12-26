using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.Core.Widgets;

public enum PieceIcon
{
    Processor,
    Memory,
    Graphics,
    Disk,
    Network,
    Clock,
    Programs,
    Star,
    Heart,
    Bolt,
    Game,
    Work,
    Music,
}

public enum PieceThickness
{
    Thin,
    Medium,
    Thick,
}

public sealed record WidgetPiece
{
    private const int LargestId = 1_000_000;
    public const int LongestText = 36;
    public const int LongestName = 20;
    public const int LargestPicture = 512 << 10;

    public int Id { get; init; }

    public PieceValue Value { get; init; }

    public PieceLook Look { get; init; }

    public int Column { get; init; }

    public int Row { get; init; }

    public int Columns { get; init; }

    public int Rows { get; init; }

    public string Text { get; init; } = "";

    public bool ShowsName { get; init; } = true;

    public bool ShowsPercent { get; init; } = true;

    public PieceIcon? Icon { get; init; }

    public string? Letters { get; init; }

    public string? Drawing { get; init; }

    public string Font { get; init; } = WidgetStyle.DefaultFont;

    public bool IsBold { get; init; } = true;

    public PieceThickness Thickness { get; init; } = PieceThickness.Medium;

    public bool FollowsState { get; init; } = true;

    public byte[]? Picture { get; init; }

    public int Right => Column + Columns;

    public int Bottom => Row + Rows;

    public Measure? Measure => Value <= PieceValue.Disk ? (Measure)(int)Value : null;

    public PieceSettings Settings => Catalogue.SettingsOf(Look) is var settings
        && settings.HasFlag(PieceSettings.Letters)
        && settings.HasFlag(PieceSettings.Percent)
        && !ShowsPercent
        && !(settings.HasFlag(PieceSettings.Name) && ShowsName)
        && Look != PieceLook.ProgramBar
        ? settings & ~PieceSettings.Letters
        : settings;

    public int LongestWords => Settings.HasFlag(PieceSettings.Words) ? LongestText : LongestName;

    internal bool IsValid =>
        Id is >= 0 and <= LargestId
        && Enum.IsDefined(Value)
        && Enum.IsDefined(Look)
        && Enum.IsDefined(Thickness)
        && Catalogue.LooksOf(Value).Contains(Look)
        && (Icon is not { } icon || Enum.IsDefined(icon))
        && (Look != PieceLook.Icon || Icon is not null)
        && (Picture is null || (Look == PieceLook.Picture && Picture.Length <= LargestPicture))
        && Text is not null
        && PieceText.Clean(Text, LongestWords) == Text
        && WidgetStyle.Fonts.Contains(Font)
        && (Letters is null || WidgetStyle.IsColorCode(Letters))
        && (Drawing is null || WidgetStyle.IsColorCode(Drawing))
        && Column is >= 0 and < WidgetDesign.MaximumColumns
        && Row is >= 0 and < WidgetDesign.MaximumRows
        && Fit() == this;

    public WidgetPiece Fit()
    {
        var wide = this with { Columns = Catalogue.ColumnsOf(this).Fit(Columns) };
        return wide with { Rows = Catalogue.RowsOf(wide).Fit(wide.Rows) };
    }

    public bool Touches(WidgetPiece other) =>
        Column < other.Right && other.Column < Right && Row < other.Bottom && other.Row < Bottom;
}

public sealed record LevelLimits(int Watch, int High, int Critical)
{
    public static LevelLimits Usual { get; } = new(70, 80, 90);

    internal bool IsValid => Watch >= 1 && Watch < High && High < Critical && Critical <= 100;

    public int Of(AlertLevel level) => level switch
    {
        AlertLevel.Watch => Watch,
        AlertLevel.High => High,
        AlertLevel.Critical => Critical,
        _ => 0,
    };

    public AlertLevel LevelOf(double percent) =>
        percent >= Critical ? AlertLevel.Critical
        : percent >= High ? AlertLevel.High
        : percent >= Watch ? AlertLevel.Watch
        : AlertLevel.Calm;

    public LevelLimits With(AlertLevel level, int percent) => level switch
    {
        AlertLevel.Watch => this with { Watch = Math.Clamp(percent, 1, High - 1) },
        AlertLevel.High => this with { High = Math.Clamp(percent, Watch + 1, Critical - 1) },
        AlertLevel.Critical => this with { Critical = Math.Clamp(percent, High + 1, 100) },
        _ => this,
    };
}

public sealed record WidgetStates
{
    public static WidgetStates Usual { get; } = new();

    public string? Calm { get; init; }

    public string? Watch { get; init; }

    public string? High { get; init; }

    public string? Critical { get; init; }

    public LevelLimits? Limits { get; init; }

    internal bool IsValid =>
        Limits is null or { IsValid: true }
        && Enum.GetValues<AlertLevel>().All(level => Of(level) is not { } color || WidgetStyle.IsColorCode(color));

    public string? Of(AlertLevel level) => level switch
    {
        AlertLevel.Calm => Calm,
        AlertLevel.Watch => Watch,
        AlertLevel.High => High,
        _ => Critical,
    };

    public WidgetStates With(AlertLevel level, string? color) => level switch
    {
        AlertLevel.Calm => this with { Calm = color },
        AlertLevel.Watch => this with { Watch = color },
        AlertLevel.High => this with { High = color },
        _ => this with { Critical = color },
    };
}

public sealed record WidgetDesign
{
    public const int MaximumPieces = 30;
    public const int MaximumColumns = 30;
    public const int MaximumRows = 48;
    public const double Edge = 8;

    private const int EmptyColumns = 14;
    private const int EmptyRows = 18;

    public IReadOnlyList<WidgetPiece> Pieces { get; init; } = [];

    public WidgetStates States { get; init; } = WidgetStates.Usual;

    public int Columns => Pieces.Count == 0 ? EmptyColumns : Pieces.Max(piece => piece.Right);

    public int Rows => Pieces.Count == 0 ? EmptyRows : Pieces.Max(piece => piece.Bottom);

    public double Width => (Columns * Catalogue.CellWidth) + (2 * Edge);

    public double Height => (Rows * Catalogue.CellHeight) + (2 * Edge);

    public bool IsFull => Pieces.Count >= MaximumPieces;

    public bool IsValid =>
        States is { IsValid: true }
        && Pieces is { Count: <= MaximumPieces }
        && Pieces.All(piece => piece is { IsValid: true })
        && Pieces.Select(piece => piece.Id).Distinct().Count() == Pieces.Count
        && (Pieces.Count == 0 || (Pieces.Min(piece => piece.Column) == 0 && Pieces.Min(piece => piece.Row) == 0))
        && Columns <= MaximumColumns
        && Rows <= MaximumRows
        && !Pieces.Any(piece => Pieces.Any(other => other.Id != piece.Id && other.Touches(piece)));

    public bool LooksLike(WidgetDesign other) =>
        States == other.States
        && Pieces.Count == other.Pieces.Count
        && Pieces.Zip(other.Pieces).All(pair =>
            pair.First with { Picture = null } == pair.Second with { Picture = null }
            && pair.First.Picture.AsSpan().SequenceEqual(pair.Second.Picture));

    public WidgetPiece? Find(int? id) => Pieces.FirstOrDefault(piece => piece.Id == id);
}
