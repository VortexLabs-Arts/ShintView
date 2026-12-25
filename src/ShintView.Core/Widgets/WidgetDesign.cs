using ShintView.Core.Measures;

namespace ShintView.Core.Widgets;

public enum BlockKind
{
    Number,
    Bar,
    Ring,
    Curve,
    Words,
    Icon,
    Picture,
    Shape,
}

public enum BlockWords
{
    Own,
    Name,
    State,
    Program,
}

public enum BlockIcon
{
    State,
    Processor,
    Memory,
    Graphics,
    Disk,
    Star,
    Heart,
    Bolt,
    Game,
}

public enum BlockShape
{
    Rectangle,
    Ellipse,
}

public enum BlockSide
{
    Left,
    Center,
    End,
}

public readonly record struct BlockArea(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public bool Contains(double x, double y) => x >= X && x <= Right && y >= Y && y <= Bottom;

    public BlockArea Grow(double by) => new(X - by, Y - by, Width + (2 * by), Height + (2 * by));
}

public sealed record WidgetBlock
{
    public const int MaximumTextLength = 60;
    public const double MinimumOpacity = 0.05;
    public const double MaximumRounding = 60;

    public int Id { get; init; }

    public BlockKind Kind { get; init; }

    public BlockArea Area { get; init; }

    public Measure Measure { get; init; }

    public BlockWords Words { get; init; }

    public string Text { get; init; } = "";

    public BlockIcon Icon { get; init; }

    public BlockShape Shape { get; init; }

    public byte[]? Picture { get; init; }

    public string? Color { get; init; }

    public bool FollowsState { get; init; }

    public string Font { get; init; } = WidgetStyle.DefaultFont;

    public bool IsBold { get; init; }

    public BlockSide Side { get; init; }

    public double Rounding { get; init; }

    public double Opacity { get; init; } = 1;

    public bool HasLetters => Kind is BlockKind.Number or BlockKind.Words;

    public bool HasRounding => Kind is BlockKind.Bar or BlockKind.Picture || (Kind == BlockKind.Shape && Shape == BlockShape.Rectangle);

    public bool HasMeasure => Kind is BlockKind.Number or BlockKind.Bar or BlockKind.Ring or BlockKind.Curve
        || (Kind == BlockKind.Words && Words == BlockWords.Name);

    public double MinimumSide => Kind is BlockKind.Bar or BlockKind.Shape ? 4 : 12;

    internal bool IsValid =>
        Enum.IsDefined(Kind)
        && Enum.IsDefined(Measure)
        && Enum.IsDefined(Words)
        && Enum.IsDefined(Icon)
        && Enum.IsDefined(Shape)
        && Enum.IsDefined(Side)
        && Text is { Length: <= MaximumTextLength }
        && Font is { Length: > 0 and < 100 }
        && (Color is null || WidgetStyle.IsColorCode(Color))
        && Area.Width >= MinimumSide
        && Area.Height >= MinimumSide
        && Rounding is >= 0 and <= MaximumRounding
        && Opacity is >= MinimumOpacity and <= 1;
}

public sealed record WidgetDesign
{
    public const int MaximumBlocks = 30;
    public const double MinimumWidth = 48;
    public const double MaximumWidth = 480;
    public const double MinimumHeight = 24;
    public const double MaximumHeight = 320;

    public double Width { get; init; } = 240;

    public double Height { get; init; } = 160;

    public IReadOnlyList<WidgetBlock> Blocks { get; init; } = [];

    public bool IsFull => Blocks.Count >= MaximumBlocks;

    public bool IsValid =>
        Width is >= MinimumWidth and <= MaximumWidth
        && Height is >= MinimumHeight and <= MaximumHeight
        && Blocks is { Count: <= MaximumBlocks }
        && Blocks.All(block => block is { IsValid: true } && IsInside(block.Area))
        && Blocks.Select(block => block.Id).Distinct().Count() == Blocks.Count;

    public bool LooksLike(WidgetDesign other) =>
        Width.Equals(other.Width) && Height.Equals(other.Height) && Blocks.SequenceEqual(other.Blocks);

    public WidgetBlock? Find(int? id) => Blocks.FirstOrDefault(block => block.Id == id);

    public WidgetBlock? At(double x, double y, double smallestTouch) => Blocks.LastOrDefault(block =>
    {
        var missing = Math.Max(0, smallestTouch - Math.Min(block.Area.Width, block.Area.Height)) / 2;
        return block.Area.Grow(missing).Contains(x, y);
    });

    private bool IsInside(BlockArea area) =>
        area is { X: >= 0, Y: >= 0 } && area.Right <= Width + 0.01 && area.Bottom <= Height + 0.01;
}
