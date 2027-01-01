using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ShintView.App.Controls;

public sealed class HueStrip : Control
{
    public override void Render(DrawingContext context)
    {
        var rainbow = new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft,
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        };
        for (var hue = 0; hue <= 360; hue += 60)
        {
            rainbow.GradientStops.Add(new GradientStop(new HsvColor(1, hue % 360, 1, 1).ToRgb(), hue / 360d));
        }

        context.DrawRectangle(rainbow, null, new Rect(Bounds.Size), 4, 4);
    }
}
