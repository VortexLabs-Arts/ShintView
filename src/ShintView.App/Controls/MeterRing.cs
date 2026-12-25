using Avalonia;
using Avalonia.Media;

namespace ShintView.App.Controls;

public sealed class MeterRing : MeterBar
{
    private const double Thickness = 4;

    protected override Type StyleKeyOverride => typeof(MeterRing);

    public override void Render(DrawingContext context)
    {
        var radius = (Math.Min(Bounds.Width, Bounds.Height) - Thickness) / 2;
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(null, new Pen(Track, Thickness), center, radius, radius);

        var share = Math.Clamp(Percent, 0, 100) / 100;
        var pen = new Pen(Fill, Thickness, lineCap: PenLineCap.Round);
        if (share >= 1)
        {
            context.DrawEllipse(null, pen, center, radius, radius);
        }
        else if (share > 0)
        {
            var angle = 2 * Math.PI * share;
            var arc = new StreamGeometry();
            using (var drawing = arc.Open())
            {
                drawing.BeginFigure(center - new Vector(0, radius), isFilled: false);
                drawing.ArcTo(
                    center + new Vector(radius * Math.Sin(angle), -radius * Math.Cos(angle)),
                    new Size(radius, radius),
                    0,
                    isLargeArc: share > 0.5,
                    SweepDirection.Clockwise);
                drawing.EndFigure(isClosed: false);
            }

            context.DrawGeometry(null, pen, arc);
        }
    }
}
