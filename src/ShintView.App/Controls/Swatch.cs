using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace ShintView.App.Controls;

public sealed class Swatch : Control
{
    public static readonly StyledProperty<string?> BrushKeyProperty =
        AvaloniaProperty.Register<Swatch, string?>(nameof(BrushKey));

    public static readonly StyledProperty<string?> ColorProperty =
        AvaloniaProperty.Register<Swatch, string?>(nameof(Color));

    static Swatch() => AffectsRender<Swatch>(
        BrushKeyProperty, ColorProperty, ThemeVariantScope.ActualThemeVariantProperty);

    public string? BrushKey
    {
        get => GetValue(BrushKeyProperty);
        set => SetValue(BrushKeyProperty, value);
    }

    public string? Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var radius = Bounds.Width >= 24 ? 6 : 3;
        var area = new Rect(Bounds.Size).Deflate(0.5);
        if (BrushKey is null && Color is null)
        {
            using (context.PushClip(new RoundedRect(area, radius)))
            {
                context.FillRectangle(Find("Card")!, area);
                context.DrawGeometry(Find("Ink"), null, new PolylineGeometry([area.TopRight, area.BottomRight, area.BottomLeft], isFilled: true));
            }
        }

        context.DrawRectangle(Fill(), new Pen(Find("FieldLine"), 1), area, radius, radius);
    }

    private IBrush? Fill() => Color is { } color ? new SolidColorBrush(Avalonia.Media.Color.Parse(color)) : BrushKey is { } key ? Find(key) : null;

    private IBrush? Find(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) ? value as IBrush : null;
}
