using SkiaSharp;

namespace ShintView.App.Controls;

/// <summary>The strokes and lights shared by every moving mark.</summary>
internal static class Comet
{
    private const int Steps = 48;

    public static void DrawRing(SKCanvas canvas, SKPoint center, double radius, double thickness, SKColor color, double opacity)
    {
        using var paint = Stroke(Faded(color, opacity), thickness);
        canvas.DrawCircle(center, (float)radius, paint);
    }

    /// <summary>An arc that is thick and sharp at <paramref name="head"/>, then gets thinner and fades towards its tail.</summary>
    public static void Draw(SKCanvas canvas, SKPoint center, double radius, double thickness, double head, double length, SKColor color)
    {
        using var shape = new SKPath();
        for (var step = 0; step <= Steps; step++)
        {
            var share = (double)step / Steps;
            Add(shape, PointAt(radius + (thickness * share / 2), length * share), isFirst: step == 0);
        }

        for (var step = Steps; step >= 0; step--)
        {
            var share = (double)step / Steps;
            Add(shape, PointAt(radius - (thickness * share / 2), length * share), isFirst: false);
        }

        shape.Close();
        var end = PointAt(radius, length);
        shape.AddCircle(end.X, end.Y, (float)thickness / 2);
        using var fade = SKShader.CreateSweepGradient(SKPoint.Empty, [color.WithAlpha(0), color], [0, (float)(length / Math.Tau)]);
        using var paint = new SKPaint { IsAntialias = true, Shader = fade };
        canvas.Save();
        canvas.Translate(center);
        canvas.RotateRadians((float)(head - length));
        canvas.DrawPath(shape, paint);
        canvas.Restore();
    }

    public static void DrawLight(SKCanvas canvas, SKPoint center, double radius, SKColor color, double opacity)
    {
        using var light = SKShader.CreateRadialGradient(center, (float)radius, [Faded(color, opacity), color.WithAlpha(0)], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = light };
        canvas.DrawCircle(center, (float)radius, paint);
    }

    public static SKPaint Stroke(SKColor color, double thickness) => new()
    {
        IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)thickness, StrokeCap = SKStrokeCap.Round, Color = color,
    };

    public static SKPoint PointAt(double radius, double angle) => new((float)(radius * Math.Cos(angle)), (float)(radius * Math.Sin(angle)));

    private static SKColor Faded(SKColor color, double opacity) => color.WithAlpha((byte)Math.Round(color.Alpha * opacity));

    private static void Add(SKPath shape, SKPoint point, bool isFirst)
    {
        if (isFirst)
        {
            shape.MoveTo(point);
        }
        else
        {
            shape.LineTo(point);
        }
    }
}
