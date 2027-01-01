namespace ShintView.Core.Widgets;

public enum WidgetCorner
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
    Free,
}

public sealed record WidgetPlace
{
    public static WidgetPlace Default { get; } = new();

    public WidgetCorner Corner { get; init; } = WidgetCorner.TopRight;

    public int X { get; init; }

    public int Y { get; init; }

    public bool StaysOnTop { get; init; }

    public bool PassesClicks { get; init; }

    public bool AlignsToCorners { get; init; } = true;

    public bool IsValid => Enum.IsDefined(Corner) && Math.Abs((long)X) < 100_000 && Math.Abs((long)Y) < 100_000;
}

public readonly record struct ScreenArea(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public sealed record DeskScreen(ScreenArea All, ScreenArea Free, double Scale);

public static class WidgetPlacement
{
    public const double Margin = 16;
    private const double Reach = 40;

    /// <summary>Where a widget held with the mouse ends up: inside one screen, and in its corner when it is close enough.</summary>
    /// <param name="screens">The main screen first.</param>
    public static WidgetPlace Settle(WidgetPlace place, int x, int y, double width, double height, IReadOnlyList<DeskScreen> screens)
    {
        var home = screens.MinBy(screen => DistanceTo(screen.All, x + (width * screen.Scale / 2), y + (height * screen.Scale / 2)))!;
        var (wide, high) = ((int)Math.Ceiling(width * home.Scale), (int)Math.Ceiling(height * home.Scale));
        var free = place with { Corner = WidgetCorner.Free, X = x, Y = y };
        var (insideX, insideY) = Locate(free, wide, high, 0, home.Free, []);
        free = free with { X = insideX, Y = insideY };
        if (!place.AlignsToCorners)
        {
            return free;
        }

        foreach (var corner in Enum.GetValues<WidgetCorner>().Where(corner => corner != WidgetCorner.Free))
        {
            var (left, top) = Locate(place with { Corner = corner }, wide, high, (int)(Margin * home.Scale), home.Free, []);
            if (Math.Abs(free.X - left) <= Reach * home.Scale && Math.Abs(free.Y - top) <= Reach * home.Scale)
            {
                return free with { Corner = home == screens[0] ? corner : WidgetCorner.Free, X = left, Y = top };
            }
        }

        return free;
    }

    private static double DistanceTo(ScreenArea area, double x, double y) => Math.Max(
        Math.Max(area.X - x, x - area.Right),
        Math.Max(area.Y - y, y - area.Bottom));

    public static (int X, int Y) Locate(
        WidgetPlace place, int width, int height, int margin, ScreenArea main, IReadOnlyList<ScreenArea> screens)
    {
        if (place.Corner == WidgetCorner.Free)
        {
            var centerX = place.X + (width / 2);
            var centerY = place.Y + (height / 2);
            var home = screens.Where(screen => screen.Contains(centerX, centerY)).Append(main).First();
            return (
                Math.Clamp(place.X, home.X, Math.Max(home.X, home.Right - width)),
                Math.Clamp(place.Y, home.Y, Math.Max(home.Y, home.Bottom - height)));
        }

        var isLeft = place.Corner is WidgetCorner.TopLeft or WidgetCorner.BottomLeft;
        var isTop = place.Corner is WidgetCorner.TopLeft or WidgetCorner.TopRight;
        return (
            isLeft ? main.X + margin : main.Right - width - margin,
            isTop ? main.Y + margin : main.Bottom - height - margin);
    }
}
