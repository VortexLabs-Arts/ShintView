using System.Text.RegularExpressions;
using ShintView.Core.Measures;

namespace ShintView.Core.Widgets;

public enum WidgetModel
{
    Mini,
    Normal,
    Complete,
    Numbers,
    Created,
}

public enum WidgetDisplay
{
    Bar,
    Ring,
    Number,
}

public enum WidgetPattern
{
    Plain,
    Dots,
    Lines,
    Grid,
}

public sealed record WidgetValue(Measure Measure, bool IsShown);

public sealed partial record WidgetStyle
{
    public const string DefaultFont = "Inter";
    public const double MinimumScale = 0.8;
    public const double MaximumScale = 1.6;
    public const double MinimumOpacity = 0.2;
    public const double MaximumRounding = 16;
    public const double MaximumPatternStrength = 0.5;

    private static readonly WidgetValue[] NoValues = [];

    public static IReadOnlyList<string> Fonts { get; } = [DefaultFont, "Segoe UI", "Arial", "Consolas"];

    public static WidgetStyle Default { get; } = new();

    public WidgetModel Model { get; init; } = WidgetModel.Normal;

    public IReadOnlyList<WidgetValue> Values { get; init; } =
        [.. Enum.GetValues<Measure>().Select(measure => new WidgetValue(measure, true))];

    public WidgetDisplay Display { get; init; }

    public double Scale { get; init; } = 1;

    public double Opacity { get; init; } = 1;

    public bool HasNoBackground { get; init; }

    public string? Background { get; init; }

    public string? Text { get; init; }

    public string? Bars { get; init; }

    public WidgetPattern Pattern { get; init; }

    public string? PatternColor { get; init; }

    public double PatternStrength { get; init; } = 0.16;

    public string Font { get; init; } = DefaultFont;

    public double Rounding { get; init; } = 8;

    public bool IsColumn { get; init; }

    public bool ColorsOnlyAlerts { get; init; }

    public WidgetDesign? Design { get; init; }

    public bool IsValid =>
        Enum.IsDefined(Model)
        && Enum.IsDefined(Display)
        && Enum.IsDefined(Pattern)
        && Values is not null
        && Values.All(value => value is not null)
        && Values.Select(value => value.Measure).Order().SequenceEqual(Enum.GetValues<Measure>())
        && Scale is >= MinimumScale and <= MaximumScale
        && Opacity is >= MinimumOpacity and <= 1
        && Rounding is >= 0 and <= MaximumRounding
        && PatternStrength is >= 0 and <= MaximumPatternStrength
        && Fonts.Contains(Font)
        && IsColor(Background)
        && IsColor(Text)
        && IsColor(Bars)
        && IsColor(PatternColor)
        && (Design is null ? Model != WidgetModel.Created : Design.IsValid);

    public bool LooksLike(WidgetStyle other) =>
        (this with { Values = NoValues, Design = null }) == (other with { Values = NoValues, Design = null })
        && Values.SequenceEqual(other.Values)
        && (Design is null ? other.Design is null : other.Design is not null && Design.LooksLike(other.Design));

    public static bool IsColorCode(string text) => ColorCode().IsMatch(text);

    private static bool IsColor(string? color) => color is null || IsColorCode(color);

    [GeneratedRegex(@"\A#[0-9A-Fa-f]{6}\z")]
    private static partial Regex ColorCode();
}
