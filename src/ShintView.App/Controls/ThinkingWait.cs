using SkiaSharp;

namespace ShintView.App.Controls;

/// <summary>The AI thinks: two lights that change speed around a soft glow. Their periods never meet, so no loop is seen.</summary>
public sealed class ThinkingWait() : WorkMark(Side)
{
    private const double Side = 120;

    protected override double StillTime => 1;

    protected override Action<SKCanvas, double> Drawing(SKColor color) => (canvas, time) =>
    {
        var center = new SKPoint((float)Side / 2, (float)Side / 2);
        var breath = 1 + (0.05 * Math.Sin(1.7 * time)) + (0.03 * Math.Sin(2.9 * time));
        var angle = (1.3 * time) + (1.4 * Math.Sin(0.9 * time)) + (2 * Math.Sin(0.37 * time));
        var glow = center + new SKPoint((float)(14 * Math.Cos(angle)), (float)(14 * Math.Sin(1.2 * angle)));
        Comet.DrawLight(canvas, glow, 27 * breath, color, opacity: 0.4);
        Comet.DrawRing(canvas, center, 38 * breath, thickness: 1.5, color, opacity: 0.15);
        Comet.Draw(canvas, center, 38 * breath, thickness: 5, angle, 2.2 + (0.8 * Math.Sin(time)), color);
        Comet.Draw(canvas, center, 28 * breath, thickness: 2.5, (-0.8 * time) + (1.1 * Math.Sin(1.3 * time)), length: 1.6, color);
    };
}
