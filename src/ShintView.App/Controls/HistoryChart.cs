using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ShintView.Core.Alerts;

namespace ShintView.App.Controls;

public sealed class HistoryChart : Control
{
    private const double SmallHeight = 40;

    public static readonly StyledProperty<IReadOnlyList<double>?> PointsProperty =
        AvaloniaProperty.Register<HistoryChart, IReadOnlyList<double>?>(nameof(Points));

    public static readonly StyledProperty<MeasureThresholds?> ThresholdsProperty =
        AvaloniaProperty.Register<HistoryChart, MeasureThresholds?>(nameof(Thresholds));

    public static readonly StyledProperty<double?> PointedShareProperty =
        AvaloniaProperty.Register<HistoryChart, double?>(nameof(PointedShare));

    public static readonly StyledProperty<IBrush?> LineProperty =
        AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Line));

    public static readonly StyledProperty<IBrush?> GridProperty =
        AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Grid));

    public static readonly StyledProperty<IBrush?> WatchProperty =
        AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Watch));

    public static readonly StyledProperty<IBrush?> HighProperty =
        AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(High));

    public static readonly StyledProperty<IBrush?> CriticalProperty =
        AvaloniaProperty.Register<HistoryChart, IBrush?>(nameof(Critical));

    static HistoryChart() => AffectsRender<HistoryChart>(
        PointsProperty,
        ThresholdsProperty,
        PointedShareProperty,
        LineProperty,
        GridProperty,
        WatchProperty,
        HighProperty,
        CriticalProperty,
        Halo.IsShownProperty);

    public IReadOnlyList<double>? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public MeasureThresholds? Thresholds
    {
        get => GetValue(ThresholdsProperty);
        set => SetValue(ThresholdsProperty, value);
    }

    public double? PointedShare
    {
        get => GetValue(PointedShareProperty);
        set => SetValue(PointedShareProperty, value);
    }

    public IBrush? Line
    {
        get => GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    public IBrush? Grid
    {
        get => GetValue(GridProperty);
        set => SetValue(GridProperty, value);
    }

    public IBrush? Watch
    {
        get => GetValue(WatchProperty);
        set => SetValue(WatchProperty, value);
    }

    public IBrush? High
    {
        get => GetValue(HighProperty);
        set => SetValue(HighProperty, value);
    }

    public IBrush? Critical
    {
        get => GetValue(CriticalProperty);
        set => SetValue(CriticalProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width;
        var height = Bounds.Height;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var gridPen = new Pen(Grid, 1);
        foreach (var share in height < SmallHeight ? (ReadOnlySpan<double>)[1] : [0, 0.5, 1])
        {
            var y = Math.Round((height - 1) * share) + 0.5;
            context.DrawLine(gridPen, new Point(0, y), new Point(width, y));
        }

        if (Points is not { Count: > 1 } points || width <= 0)
        {
            return;
        }

        Draw(context, new Size(width, height), points, LevelOf, BrushOf, 1.5, hasHalo: Halo.GetIsShown(this));

        if (PointedShare is { } pointed)
        {
            var index = (int)Math.Round(pointed * (points.Count - 1));
            var x = width * index / (points.Count - 1);
            context.DrawLine(new Pen(Line, 1), new Point(x, 0), new Point(x, height));
            context.DrawEllipse(BrushOf(LevelOf(points[index])), null, new Point(x, Y(points[index], height)), 3, 3);
        }
    }

    public static void Draw(
        DrawingContext context,
        Size size,
        IReadOnlyList<double> points,
        Func<double, AlertLevel> levelOf,
        Func<AlertLevel, IBrush?> brushOf,
        double thickness,
        bool isFilled = false,
        bool hasHalo = false)
    {
        const double shade = 0.4;
        var curves = Curves(points, size.Width, size.Height, levelOf);
        foreach (var (level, line) in hasHalo ? curves : [])
        {
            context.DrawGeometry(
                null,
                new Pen(Halo.Around(brushOf(level)), thickness + (2 * Halo.Width), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round),
                new PolylineGeometry(line, isFilled: false));
        }

        foreach (var (level, line) in curves)
        {
            var brush = brushOf(level);
            if (isFilled && brush is ISolidColorBrush solid)
            {
                Point[] around = [new Point(line[0].X, size.Height), .. line, new Point(line[^1].X, size.Height)];
                context.DrawGeometry(new SolidColorBrush(solid.Color, shade), null, new PolylineGeometry(around, isFilled: true));
            }

            context.DrawGeometry(
                null, new Pen(brush, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), new PolylineGeometry(line, isFilled: false));
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetCurrentValue(PointedShareProperty, Math.Clamp(e.GetPosition(this).X / Bounds.Width, 0, 1));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetCurrentValue(PointedShareProperty, null);
    }

    private static double Y(double percent, double height) =>
        1 + ((height - 2) * (1 - (Math.Clamp(percent, 0, 100) / 100)));

    private static List<(AlertLevel Level, Point[] Line)> Curves(
        IReadOnlyList<double> points, double width, double height, Func<double, AlertLevel> levelOf)
    {
        var curves = new List<(AlertLevel, Point[])>();
        var start = 0;
        while (start < points.Count - 1)
        {
            var level = levelOf(Math.Max(points[start], points[start + 1]));
            var end = start + 1;
            while (end < points.Count - 1 && levelOf(Math.Max(points[end], points[end + 1])) == level)
            {
                end++;
            }

            curves.Add((level, [.. Enumerable.Range(start, end - start + 1).Select(PointAt)]));
            start = end;
        }

        return curves;

        Point PointAt(int index) => new(width * index / (points.Count - 1), Y(points[index], height));
    }

    private AlertLevel LevelOf(double percent) => Thresholds?.LevelOf(percent) ?? AlertLevel.Calm;

    private IBrush? BrushOf(AlertLevel level) => level switch
    {
        AlertLevel.Watch => Watch,
        AlertLevel.High => High,
        AlertLevel.Critical => Critical,
        _ => Line,
    };
}
