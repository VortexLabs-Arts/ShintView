using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using SkiaSharp;

namespace ShintView.App.Controls;

/// <summary>A long work whose real progress is known: a ring that fills, with a light at its end.</summary>
public sealed class ProgressRing() : WorkMark(Side)
{
    private const double Side = 120;
    private const double Radius = 40;
    private const double Thickness = 8;
    private const double Top = -Math.PI / 2;

    public static readonly StyledProperty<double> PercentProperty = MeterBar.PercentProperty.AddOwner<ProgressRing>();

    public double Percent
    {
        get => GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    protected override double StillTime => 0;

    protected override Action<SKCanvas, double> Drawing(SKColor color)
    {
        var filled = Math.Tau * Math.Clamp(Percent, 0, 100) / 100;
        return (canvas, time) =>
        {
            var center = new SKPoint((float)Side / 2, (float)Side / 2);
            Comet.DrawRing(canvas, center, Radius, Thickness, color, opacity: 0.13);
            Comet.DrawLight(canvas, center + Comet.PointAt(Radius, Top + filled), 12 + (2 * Math.Sin(6 * time)) + (2 * Math.Sin(9.7 * time)), color, opacity: 0.6);
            if (filled > 0)
            {
                using var stroke = Comet.Stroke(color, Thickness);
                var area = SKRect.Create(center.X - (float)Radius, center.Y - (float)Radius, (float)Radius * 2, (float)Radius * 2);
                canvas.DrawArc(area, startAngle: -90, (float)(filled * 180 / Math.PI), useCenter: false, stroke);
            }
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PercentProperty)
        {
            Refresh();
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(ProgressRing ring) : ControlAutomationPeer(ring), IRangeValueProvider
    {
        public bool IsReadOnly => true;

        public double Minimum => 0;

        public double Maximum => 100;

        public double Value => ring.Percent;

        public double LargeChange => 0;

        public double SmallChange => 0;

        public void SetValue(double value)
        {
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ProgressBar;
    }
}
