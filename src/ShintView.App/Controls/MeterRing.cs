using Avalonia;
using Avalonia.Media;

namespace ShintView.App.Controls;

public sealed class MeterRing : MeterBar
{
    private const double Thickness = 4;

    protected override Type StyleKeyOverride => typeof(MeterRing);

    public override void Render(DrawingContext context)
    {
        Draw(context, new Rect(Bounds.Size), Percent, Track, Fill, Thickness, Halo.Around(this, Fill));
    }

    public static void Draw(DrawingContext context, Rect area, double percent, IBrush? track, IBrush? fill, double thickness, IBrush? around = null)
    {
        var radius = (Math.Min(area.Width, area.Height) - thickness) / 2;
        var center = area.Center;
        if (around is not null)
        {
            context.DrawEllipse(null, new Pen(around, thickness + (2 * Halo.Width)), center, radius, radius);
        }

        context.DrawEllipse(null, new Pen(track, thickness), center, radius, radius);

        var share = Math.Clamp(percent, 0, 100) / 100;
        var pen = new Pen(fill, thickness, lineCap: PenLineCap.Round);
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
