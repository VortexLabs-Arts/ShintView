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

public readonly record struct Tile(int Node, TileBounds Bounds, TileKind Kind, int ItemCount);

public sealed record TreemapOptions(double HeaderHeight, double Gap, double MinimumSide, int MaximumDepth)
{
    public static TreemapOptions Default { get; } = new(HeaderHeight: 20, Gap: 2, MinimumSide: 16, MaximumDepth: 2);
}

public static class TreemapLayout
{
    private const double DominantShare = 0.9;

    public static IReadOnlyList<Tile> Arrange(DiskTree tree, int folder, double width, double height, TreemapOptions options)
    {
        var tiles = new List<Tile>();
        if (width > 0 && height > 0 && tree.Size(folder) > 0)
        {
            Fill(tree, folder, new TileBounds(0, 0, width, height), depth: 1, options, tiles);
        }

        return tiles;
    }

    private static void Fill(
        DiskTree tree, int folder, TileBounds area, int depth, TreemapOptions options, List<Tile> tiles)
    {
        var children = tree.Children(folder);
        var areaPerByte = area.Area / tree.Size(folder);
        var minimumArea = options.MinimumSide * options.MinimumSide;

        var visible = 0;
        long shownSize = 0;
        while (visible < children.Length && tree.Size(children[visible]) * areaPerByte >= minimumArea)
        {
            shownSize += tree.Size(children[visible]);
            visible++;
        }

        var restSize = tree.Size(folder) - shownSize;
        var restCount = children.Length - visible;
        var hasRest = restSize * areaPerByte >= minimumArea;

        var areas = new double[visible + (hasRest ? 1 : 0)];
        var scale = area.Area / (hasRest ? tree.Size(folder) : Math.Max(1, shownSize));
        for (var index = 0; index < visible; index++)
        {
            areas[index] = tree.Size(children[index]) * scale;
        }

        if (hasRest)
        {
            areas[visible] = restSize * scale;
        }

        var bounds = Squarify(areas, area);
        for (var index = 0; index < visible; index++)
        {
            Place(tree, children[index], bounds[index], depth, options, tiles);
        }

        if (hasRest)
        {
            tiles.Add(new Tile(folder, Shrink(bounds[visible], options.Gap), TileKind.SmallItems, restCount));
        }
    }

    private static void Place(
        DiskTree tree, int node, TileBounds bounds, int depth, TreemapOptions options, List<Tile> tiles)
    {
        var tile = Shrink(bounds, options.Gap);
        var inside = new TileBounds(
            tile.X + options.Gap,
            tile.Y + options.HeaderHeight,
            tile.Width - (2 * options.Gap),
            tile.Height - options.HeaderHeight - options.Gap);
        var opens = tree.IsFolder(node)
            && depth < options.MaximumDepth
            && inside.Width >= options.HeaderHeight * 4
            && inside.Height >= options.HeaderHeight * 2;

        tiles.Add(new Tile(node, tile, opens ? TileKind.OpenFolder : TileKind.Item, 1));
        if (opens)
        {
            Fill(tree, node, inside, HasDominantFolder(tree, node) ? depth : depth + 1, options, tiles);
        }
    }

    private static bool HasDominantFolder(DiskTree tree, int folder)
    {
        var children = tree.Children(folder);
        return children.Length > 0
            && tree.IsFolder(children[0])
            && tree.Size(children[0]) >= DominantShare * tree.Size(folder);
    }

    private static TileBounds Shrink(TileBounds bounds, double gap) =>
        new(bounds.X, bounds.Y, Math.Max(1, bounds.Width - gap), Math.Max(1, bounds.Height - gap));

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

            free = PlaceRow(areas[start..end], sum, free, result.AsSpan(start, end - start));
            start = end;
        }

        return result;
    }

    private static TileBounds PlaceRow(ReadOnlySpan<double> areas, double sum, TileBounds free, Span<TileBounds> result)
    {
        if (free.Width >= free.Height)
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
