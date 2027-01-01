using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShintView.Core.Widgets;

namespace ShintView.App.Controls;

public sealed class PatternLayer : Control
{
    private const double Step = 8;

    public static readonly StyledProperty<WidgetPattern> PatternProperty =
        AvaloniaProperty.Register<PatternLayer, WidgetPattern>(nameof(Pattern));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<PatternLayer, IBrush?>(nameof(Foreground));

    static PatternLayer()
    {
        AffectsRender<PatternLayer>(PatternProperty, ForegroundProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<PatternLayer>(false);
    }

    public WidgetPattern Pattern
    {
        get => GetValue(PatternProperty);
        set => SetValue(PatternProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Pattern == WidgetPattern.Plain)
        {
            return;
        }

        var drawing = new StreamGeometry();
        using (var pencil = drawing.Open())
        {
            if (Pattern == WidgetPattern.Dots)
            {
                AddDots(pencil);
            }
            else
            {
                AddLines(pencil, isGrid: Pattern == WidgetPattern.Grid);
            }
        }

        if (Pattern == WidgetPattern.Dots)
        {
            context.DrawGeometry(Foreground, null, drawing);
        }
        else
        {
            context.DrawGeometry(null, new Pen(Foreground, 1), drawing);
        }
    }

    private void AddDots(StreamGeometryContext pencil)
    {
        const double radius = 0.9;
        for (var y = Step / 2; y < Bounds.Height; y += Step)
        {
            for (var x = Step / 2; x < Bounds.Width; x += Step)
            {
                pencil.BeginFigure(new Point(x - radius, y), isFilled: true);
                pencil.ArcTo(new Point(x + radius, y), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
                pencil.ArcTo(new Point(x - radius, y), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
                pencil.EndFigure(isClosed: true);
            }
        }
    }

    private void AddLines(StreamGeometryContext pencil, bool isGrid)
    {
        for (var y = Step - 0.5; y < Bounds.Height; y += Step)
        {
            AddLine(pencil, new Point(0, y), new Point(Bounds.Width, y));
        }

        for (var x = Step - 0.5; isGrid && x < Bounds.Width; x += Step)
        {
            AddLine(pencil, new Point(x, 0), new Point(x, Bounds.Height));
        }
    }

    private static void AddLine(StreamGeometryContext pencil, Point start, Point end)
    {
        pencil.BeginFigure(start, isFilled: false);
        pencil.LineTo(end);
        pencil.EndFigure(isClosed: false);
    }
}
