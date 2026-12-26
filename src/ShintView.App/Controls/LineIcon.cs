using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace ShintView.App.Controls;

public class LineIcon : Control
{
    private const double DrawingSize = 24;

    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<LineIcon, Geometry?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<LineIcon>();

    public static readonly StyledProperty<IBrush?> OutlineProperty =
        AvaloniaProperty.Register<LineIcon, IBrush?>(nameof(Outline));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<LineIcon, double>(nameof(StrokeThickness), 1.75);

    static LineIcon()
    {
        AffectsRender<LineIcon>(DataProperty, ForegroundProperty, OutlineProperty, StrokeThicknessProperty, Halo.IsShownProperty);
        WidthProperty.OverrideDefaultValue<LineIcon>(20);
        HeightProperty.OverrideDefaultValue<LineIcon>(20);
        IsHitTestVisibleProperty.OverrideDefaultValue<LineIcon>(false);
    }

    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public IBrush? Outline
    {
        get => GetValue(OutlineProperty);
        set => SetValue(OutlineProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Data is not null)
        {
            Draw(context, new Rect(Bounds.Size), Data, Foreground, StrokeThickness, Outline ?? Halo.Around(this, Foreground));
        }
    }

    public static void Draw(DrawingContext context, Rect area, Geometry data, IBrush? foreground, double thickness, IBrush? around = null)
    {
        var scale = Math.Min(area.Width, area.Height) / DrawingSize;
        var corner = area.Center - new Point(scale * DrawingSize / 2, scale * DrawingSize / 2);
        var pen = new Pen(foreground, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(corner.X, corner.Y)))
        {
            if (around is { } outline)
            {
                var wide = new Pen(outline, thickness + (2 * Halo.Width / scale), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                context.DrawGeometry(outline, wide, data);
            }

            context.DrawGeometry(null, pen, data);
        }
    }
}
