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

    public bool IsValid => Enum.IsDefined(Corner) && Math.Abs((long)X) < 100_000 && Math.Abs((long)Y) < 100_000;
}

public readonly record struct ScreenArea(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public static class WidgetPlacement
{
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
