using ShintView.Core.Measures;

namespace ShintView.Core.Widgets;

public enum WidgetModel
{
    Mini,
    Normal,
    Complete,
}

public enum WidgetCorner
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
}

public sealed record WidgetValue(Measure Measure, bool IsShown);

public sealed record WidgetStyle(
    WidgetModel Model,
    IReadOnlyList<WidgetValue> Values,
    double Scale,
    WidgetCorner Corner,
    double Opacity,
    string? Background,
    string? Text,
    string Font,
    double Rounding)
{
    public const string DefaultFont = "Inter";

    public static WidgetStyle Default { get; } = new(
        WidgetModel.Normal,
        [
            new(Measure.Processor, true),
            new(Measure.Memory, true),
            new(Measure.Graphics, true),
            new(Measure.Disk, true),
        ],
        Scale: 1,
        WidgetCorner.TopRight,
        Opacity: 1,
        Background: null,
        Text: null,
        DefaultFont,
        Rounding: 8);
}
