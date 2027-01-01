using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace ShintView.App.Controls;

public sealed class Logo : Control
{
    private static readonly Geometry Frame = Geometry.Parse("M12 2.5a8.5 8.5 0 1 0 0 17a8.5 8.5 0 1 0 0 -17Z");
    private static readonly Geometry Reflection = Geometry.Parse("M8.5 11.5l4 -4M11.5 14.5l4.5 -4.5");
    private static readonly Geometry Stand = Geometry.Parse("M7 22h10");

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<Logo>();

    static Logo()
    {
        AffectsRender<Logo>(ForegroundProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<Logo>(false);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var scale = Math.Min(Bounds.Width, Bounds.Height) / 24;
        var pen = new Pen(Foreground, 1.75, lineCap: PenLineCap.Round);
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(null, pen, Frame);
            context.DrawGeometry(null, pen, Reflection);
            context.DrawGeometry(null, pen, Stand);
        }
    }
}
