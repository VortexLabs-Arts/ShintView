using SkiaSharp;

namespace ShintView.App.Controls;

/// <summary>A short wait: a small ring with a light that turns.</summary>
public sealed class SmallWait() : WorkMark(Side)
{
    private const double Side = 18;
    private const double Radius = 6;
    private const double Thickness = 2;
    private const double Length = 3.5;

    protected override double StillTime => 0;

    protected override Action<SKCanvas, double> Drawing(SKColor color) => (canvas, time) =>
    {
        var center = new SKPoint((float)Side / 2, (float)Side / 2);
        Comet.DrawRing(canvas, center, Radius, Thickness, color, opacity: 0.15);
        Comet.Draw(canvas, center, Radius, Thickness, 5 * time, Length, color);
    };
}
