using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace ShintView.App.Controls;

public sealed class ColorPickedEventArgs(double saturation, double brightness) : EventArgs
{
    public double Saturation { get; } = saturation;

    public double Brightness { get; } = brightness;
}

public sealed class ColorField : Control
{
    private const double KeyStep = 0.02;
    private const double Radius = 6;

    private static readonly Color White = new HsvColor(1, 0, 0, 1).ToRgb();
    private static readonly Color Black = new HsvColor(1, 0, 0, 0).ToRgb();

    public static readonly StyledProperty<HsvColor> ShadeProperty =
        AvaloniaProperty.Register<ColorField, HsvColor>(nameof(Shade));

    static ColorField()
    {
        AffectsRender<ColorField>(ShadeProperty, IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<ColorField>(true);
    }

    public event EventHandler<ColorPickedEventArgs>? Picked;

    public HsvColor Shade
    {
        get => GetValue(ShadeProperty);
        set => SetValue(ShadeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size);
        using (context.PushClip(new RoundedRect(area, Radius)))
        {
            context.FillRectangle(Fade(White, new HsvColor(1, Shade.H, 1, 1).ToRgb(), isVertical: false), area);
            context.FillRectangle(Fade(Colors.Transparent, Black, isVertical: true), area);
        }

        var point = new Point(Shade.S * area.Width, (1 - Shade.V) * area.Height);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(Black), 4), point, 6, 6);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(White), 2), point, 6, 6);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Pointer.Capture(this);
        Focus();
        PickAt(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this)
        {
            PickAt(e.GetPosition(this));
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var (saturation, brightness) = e.Key switch
        {
            Key.Left => (-KeyStep, 0d),
            Key.Right => (KeyStep, 0d),
            Key.Up => (0d, KeyStep),
            Key.Down => (0d, -KeyStep),
            _ => (0d, 0d),
        };
        if (saturation != 0 || brightness != 0)
        {
            Pick(Shade.S + saturation, Shade.V + brightness);
            e.Handled = true;
        }
    }

    private static LinearGradientBrush Fade(Color start, Color end, bool isVertical) => new()
    {
        StartPoint = RelativePoint.TopLeft,
        EndPoint = isVertical ? new RelativePoint(0, 1, RelativeUnit.Relative) : new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = { new GradientStop(start, 0), new GradientStop(end, 1) },
    };

    private void PickAt(Point position) =>
        Pick(position.X / Bounds.Width, 1 - (position.Y / Bounds.Height));

    private void Pick(double saturation, double brightness) =>
        Picked?.Invoke(this, new ColorPickedEventArgs(Math.Clamp(saturation, 0, 1), Math.Clamp(brightness, 0, 1)));
}
