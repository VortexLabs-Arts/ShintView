using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShintView.Core.Alerts;

namespace ShintView.App.Controls;

public class MeterBar : Control
{
    public static readonly StyledProperty<double> PercentProperty =
        AvaloniaProperty.Register<MeterBar, double>(nameof(Percent));

    public static readonly StyledProperty<AlertLevel> LevelProperty =
        AvaloniaProperty.Register<MeterBar, AlertLevel>(nameof(Level));

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<MeterBar, IBrush?>(nameof(Track));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<MeterBar, IBrush?>(nameof(Fill));

    static MeterBar() => AffectsRender<MeterBar>(PercentProperty, TrackProperty, FillProperty, Halo.IsShownProperty);

    public double Percent
    {
        get => GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    public AlertLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public IBrush? Track
    {
        get => GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var radius = Bounds.Height / 2;
        var area = new Rect(Bounds.Size);
        if (Halo.Around(this, Fill) is { } around)
        {
            context.DrawRectangle(around, null, area.Inflate(Halo.Width), radius + Halo.Width, radius + Halo.Width);
        }

        context.DrawRectangle(Track, null, area, radius, radius);

        var share = Math.Clamp(Percent, 0, 100) / 100;
        if (share > 0)
        {
            var width = Math.Max(Bounds.Height, area.Width * share);
            context.DrawRectangle(Fill, null, area.WithWidth(width), radius, radius);
        }
    }
}
