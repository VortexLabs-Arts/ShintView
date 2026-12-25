namespace ShintView.Core.Widgets;

public sealed record Guide(bool IsVertical, double At);

public sealed record Snapping(double Reach, double Step);

public static class DesignEditing
{
    public const double GridStep = 4;

    public static WidgetDesign Add(this WidgetDesign design, WidgetBlock block)
    {
        if (design.IsFull)
        {
            return design;
        }

        var added = block with { Id = design.Blocks.Select(other => other.Id).DefaultIfEmpty().Max() + 1, Area = design.Fit(block, block.Area) };
        return design with
        {
            Blocks = block.Kind is BlockKind.Shape or BlockKind.Picture ? [added, .. design.Blocks] : [.. design.Blocks, added],
        };
    }

    public static BlockArea FreePlace(this WidgetDesign design, double width, double height)
    {
        const double margin = 12;
        for (var y = margin; y + height <= design.Height - margin; y += GridStep)
        {
            for (var x = margin; x + width <= design.Width - margin; x += GridStep)
            {
                var area = new BlockArea(x, y, width, height);
                if (!design.Blocks.Any(block => block.Kind is not (BlockKind.Shape or BlockKind.Picture) && Overlap(block.Area, area.Grow(3))))
                {
                    return area;
                }
            }
        }

        return new BlockArea((design.Width - width) / 2, (design.Height - height) / 2, width, height);
    }

    public static WidgetDesign Replace(this WidgetDesign design, WidgetBlock block) => design with
    {
        Blocks = [.. design.Blocks.Select(other => other.Id == block.Id ? block with { Area = design.Fit(block, block.Area) } : other)],
    };

    public static WidgetDesign Remove(this WidgetDesign design, int id) => design with { Blocks = [.. design.Blocks.Where(block => block.Id != id)] };

    public static WidgetDesign Reorder(this WidgetDesign design, int id, int by)
    {
        var blocks = design.Blocks.ToList();
        var from = blocks.FindIndex(block => block.Id == id);
        var to = Math.Clamp(from + by, 0, blocks.Count - 1);
        if (from < 0)
        {
            return design;
        }

        var moved = blocks[from];
        blocks.RemoveAt(from);
        blocks.Insert(to, moved);
        return design with { Blocks = blocks };
    }

    public static WidgetDesign Resize(this WidgetDesign design, double width, double height)
    {
        var resized = design with
        {
            Width = Math.Clamp(width, WidgetDesign.MinimumWidth, WidgetDesign.MaximumWidth),
            Height = Math.Clamp(height, WidgetDesign.MinimumHeight, WidgetDesign.MaximumHeight),
        };
        return resized with { Blocks = [.. design.Blocks.Select(block => block with { Area = resized.Fit(block, block.Area) })] };
    }

    public static BlockArea Fit(this WidgetDesign design, WidgetBlock block, BlockArea area)
    {
        var width = Math.Clamp(area.Width, block.MinimumSide, design.Width);
        var height = Math.Clamp(area.Height, block.MinimumSide, design.Height);
        return new BlockArea(
            Math.Clamp(area.X, 0, design.Width - width), Math.Clamp(area.Y, 0, design.Height - height), width, height);
    }

    public static (WidgetDesign Design, IReadOnlyList<Guide> Guides) Move(
        this WidgetDesign design, WidgetBlock block, double x, double y, Snapping snapping)
    {
        var area = block.Area with { X = x, Y = y };
        var (left, vertical) = Snap(
            [area.X, area.X + (area.Width / 2), area.Right], Lines(design, block, isVertical: true), snapping);
        var (top, horizontal) = Snap(
            [area.Y, area.Y + (area.Height / 2), area.Bottom], Lines(design, block, isVertical: false), snapping);
        return (design.Replace(block with { Area = area with { X = x + left, Y = y + top } }), GuidesOf(vertical, horizontal));
    }

    public static (WidgetDesign Design, IReadOnlyList<Guide> Guides) Stretch(
        this WidgetDesign design, WidgetBlock block, bool fromLeft, bool fromTop, double x, double y, Snapping snapping)
    {
        var area = block.Area;
        var (across, vertical) = Snap([x], Lines(design, block, isVertical: true), snapping);
        var (down, horizontal) = Snap([y], Lines(design, block, isVertical: false), snapping);
        var (left, right) = Edges(fromLeft, x + across, area.X, area.Right, design.Width, block.MinimumSide);
        var (top, bottom) = Edges(fromTop, y + down, area.Y, area.Bottom, design.Height, block.MinimumSide);
        return (design.Replace(block with { Area = new BlockArea(left, top, right - left, bottom - top) }), GuidesOf(vertical, horizontal));
    }

    private static (double Start, double End) Edges(bool movesStart, double at, double start, double end, double limit, double minimum) => movesStart
        ? (Math.Clamp(at, 0, Math.Max(0, end - minimum)), end)
        : (start, Math.Clamp(at, Math.Min(limit, start + minimum), limit));

    private static (double Shift, double? Guide) Snap(ReadOnlySpan<double> edges, double[] lines, Snapping snapping)
    {
        double? shift = null;
        double? guide = null;
        foreach (var edge in edges)
        {
            foreach (var line in lines)
            {
                var distance = line - edge;
                if (Math.Abs(distance) <= snapping.Reach && !(Math.Abs(distance) >= Math.Abs(shift ?? double.MaxValue)))
                {
                    (shift, guide) = (distance, line);
                }
            }
        }

        var step = Math.Max(1, snapping.Step);
        return (shift ?? (Math.Round(edges[0] / step) * step) - edges[0], guide);
    }

    private static double[] Lines(WidgetDesign design, WidgetBlock block, bool isVertical)
    {
        var size = isVertical ? design.Width : design.Height;
        return
        [
            0,
            size / 2,
            size,
            .. design.Blocks.Where(other => other.Id != block.Id).Select(other => other.Area).SelectMany(area => isVertical
                ? (double[])[area.X, area.X + (area.Width / 2), area.Right]
                : [area.Y, area.Y + (area.Height / 2), area.Bottom]),
        ];
    }

    private static Guide[] GuidesOf(double? vertical, double? horizontal) =>
    [
        .. vertical is { } x ? (Guide[])[new Guide(IsVertical: true, x)] : [],
        .. horizontal is { } y ? (Guide[])[new Guide(IsVertical: false, y)] : [],
    ];

    private static bool Overlap(BlockArea first, BlockArea second) =>
        first.X < second.Right && second.X < first.Right && first.Y < second.Bottom && second.Y < first.Bottom;
}
