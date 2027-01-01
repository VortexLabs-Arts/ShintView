namespace ShintView.Core.Disk;

public readonly record struct TileBounds(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public double Area => Width * Height;

    public bool Contains(double x, double y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public enum TileKind
{
    Item,
    OpenFolder,
    SmallItems,
}

// Last: the end of the path for an open folder, the biggest of the group for small items.
public readonly record struct Tile(int Node, int Last, TileBounds Bounds, TileKind Kind, int ItemCount, long Size);

public sealed record TreemapOptions(double HeaderHeight, double Gap, double LabelWidth, double LabelHeight, int MaximumDepth)
{
    public static TreemapOptions Default { get; } = new(HeaderHeight: 24, Gap: 4, LabelWidth: 56, LabelHeight: 24, MaximumDepth: 2);
}

public static class TreemapLayout
{
    private const double DominantShare = 0.9;
    private const double WorthShowing = 256;

    public static IReadOnlyList<Tile> Arrange(DiskTree tree, int folder, double width, double height, TreemapOptions options)
    {
        var tiles = new List<Tile>();
        if (width > 0 && height > 0 && tree.Size(folder) > 0)
        {
            Fill(tree, folder, folder, new TileBounds(0, 0, width, height), depth: 1, options, tiles);
        }

        return tiles;
    }

    // Every item gets a tile only if its name fits there. The others share one strip at the bottom.
    private static void Fill(
        DiskTree tree, int folder, int last, TileBounds area, int depth, TreemapOptions options, List<Tile> tiles)
    {
        var (items, count) = Biggest(tree, folder, last, options.LabelWidth * options.LabelHeight / area.Area * tree.Size(folder));
        var visible = items.Count;
        while (true)
        {
            var shown = items.Take(visible).Sum(tree.Size);
            var rest = tree.Size(folder) - shown;
            var stripHeight = rest * area.Area / tree.Size(folder) < WorthShowing || area.Height < 2 * options.LabelHeight ? 0
                : visible == 0 ? area.Height
                : Math.Max(options.LabelHeight + options.Gap, area.Height * rest / tree.Size(folder));
            var free = area with { Height = area.Height - stripHeight };
            double[] areas = [.. items.Take(visible).Select(node => tree.Size(node) * free.Area / shown)];
            var bounds = Squarify(areas, free);
            if (bounds.Any(IsNarrow) && area.Height >= 2 * options.LabelHeight)
            {
                bounds = Stack(areas, free);
                if (bounds.Any(IsNarrow))
                {
                    visible--;
                    continue;
                }
            }

            for (var index = 0; index < visible; index++)
            {
                Place(tree, items[index], bounds[index], depth, options, tiles);
            }

            if (stripHeight > 0)
            {
                var strip = Shrink(new TileBounds(area.X, free.Bottom, area.Width, stripHeight), options.Gap);
                var first = visible < items.Count ? items[visible] : Biggest(tree, folder, last, 0, visible + 1).Items[visible];
                tiles.Add(count - visible == 1
                    ? new Tile(first, first, strip, TileKind.Item, 1, rest)
                    : new Tile(folder, first, strip, TileKind.SmallItems, count - visible, rest));
            }

            return;
        }

        bool IsNarrow(TileBounds one) => one.Width < options.LabelWidth + options.Gap || one.Height < options.LabelHeight + options.Gap;
    }

    private static void Place(
        DiskTree tree, int node, TileBounds bounds, int depth, TreemapOptions options, List<Tile> tiles)
    {
        var tile = Shrink(bounds, options.Gap);
        var inside = new TileBounds(
            tile.X + options.Gap,
            tile.Y + options.HeaderHeight,
            tile.Width - options.Gap,
            tile.Height - options.HeaderHeight);
        var opens = tree.IsFolder(node)
            && depth < options.MaximumDepth
            && inside.Width >= options.LabelWidth * 1.5
            && inside.Height >= options.LabelHeight * 2;
        var last = opens ? EndOfPath(tree, node) : node;
        tiles.Add(new Tile(node, last, tile, opens ? TileKind.OpenFolder : TileKind.Item, 1, tree.Size(node)));
        if (opens)
        {
            Fill(tree, node, last, inside, depth + 1, options, tiles);
        }
    }

    // The items of a path that has become one frame, biggest first, and how many there are in all.
    private static (List<int> Items, int Count) Biggest(DiskTree tree, int folder, int last, double minimumSize, int most = int.MaxValue)
    {
        var items = new List<int>();
        var count = 0;
        for (int current = last, inner = -1; ; inner = current, current = tree.Parent(current))
        {
            var children = tree.Children(current);
            count += children.Length - (inner < 0 ? 0 : 1);
            for (var index = 0; index < Math.Min(children.Length, (long)most + 1) && tree.Size(children[index]) >= minimumSize; index++)
            {
                if (children[index] != inner)
                {
                    items.Add(children[index]);
                }
            }

            if (current == folder)
            {
                break;
            }
        }

        items.Sort((one, other) => tree.Size(other).CompareTo(tree.Size(one)) is not 0 and var order ? order : one.CompareTo(other));
        return (items, count);
    }

    private static int EndOfPath(DiskTree tree, int folder)
    {
        while (tree.Children(folder) is [var first, ..]
            && tree.IsFolder(first)
            && tree.Children(first).Length > 0
            && tree.Size(first) >= DominantShare * tree.Size(folder))
        {
            folder = first;
        }

        return folder;
    }

    private static TileBounds Shrink(TileBounds bounds, double gap) =>
        new(bounds.X, bounds.Y, Math.Max(1, bounds.Width - gap), Math.Max(1, bounds.Height - gap));

    private static TileBounds[] Stack(ReadOnlySpan<double> areas, TileBounds free)
    {
        var result = new TileBounds[areas.Length];
        PlaceRow(areas, free.Area, free, result, isColumn: true);
        return result;
    }

    private static TileBounds[] Squarify(ReadOnlySpan<double> areas, TileBounds free)
    {
        var result = new TileBounds[areas.Length];
        var start = 0;
        while (start < areas.Length)
        {
            var side = Math.Min(free.Width, free.Height);
            var end = start + 1;
            var sum = areas[start];
            var worst = WorstRatio(areas[start], areas[start], sum, side);
            while (end < areas.Length)
            {
                var nextSum = sum + areas[end];
                var nextWorst = WorstRatio(areas[start], areas[end], nextSum, side);
                if (nextWorst > worst)
                {
                    break;
                }

                sum = nextSum;
                worst = nextWorst;
                end++;
            }

            free = PlaceRow(areas[start..end], sum, free, result.AsSpan(start, end - start), isColumn: free.Width >= free.Height);
            start = end;
        }

        return result;
    }

    private static TileBounds PlaceRow(ReadOnlySpan<double> areas, double sum, TileBounds free, Span<TileBounds> result, bool isColumn)
    {
        if (isColumn)
        {
            var width = free.Height > 0 ? sum / free.Height : 0;
            var y = free.Y;
            for (var index = 0; index < areas.Length; index++)
            {
                var height = width > 0 ? areas[index] / width : 0;
                result[index] = new TileBounds(free.X, y, width, height);
                y += height;
            }

            return new TileBounds(free.X + width, free.Y, Math.Max(0, free.Width - width), free.Height);
        }

        var rowHeight = sum / free.Width;
        var x = free.X;
        for (var index = 0; index < areas.Length; index++)
        {
            var width = rowHeight > 0 ? areas[index] / rowHeight : 0;
            result[index] = new TileBounds(x, free.Y, width, rowHeight);
            x += width;
        }

        return new TileBounds(free.X, free.Y + rowHeight, free.Width, Math.Max(0, free.Height - rowHeight));
    }

    private static double WorstRatio(double largest, double smallest, double sum, double side)
    {
        var squaredSide = side * side;
        var squaredSum = sum * sum;
        return Math.Max(squaredSide * largest / squaredSum, squaredSum / (squaredSide * smallest));
    }
}
