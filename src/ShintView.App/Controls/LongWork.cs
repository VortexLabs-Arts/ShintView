using Avalonia;

namespace ShintView.App.Controls;

/// <summary>A long work whose real progress is known. The figures go under the ring.</summary>
public sealed class LongWork : Waiting
{
    public static readonly StyledProperty<double> PercentProperty = MeterBar.PercentProperty.AddOwner<LongWork>();

    public double Percent
    {
        get => GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }
}
