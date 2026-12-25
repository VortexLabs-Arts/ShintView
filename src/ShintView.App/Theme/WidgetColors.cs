using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using ShintView.Core.Design;
using ShintView.Core.Widgets;

namespace ShintView.App.Theme;

public static class WidgetColors
{
    private static readonly ThemeVariant[] Themes = [ThemeVariant.Dark, ThemeVariant.Light];

    public static string Named(string key, ThemeVariant? theme = null) =>
        Application.Current!.TryFindResource(key, theme ?? ThemeVariant.Default, out var value)
            ? value switch
            {
                Color color => Hex(color),
                ISolidColorBrush brush => Hex(brush.Color),
                _ => throw new InvalidOperationException($"{key} is not a color."),
            }
            : throw new InvalidOperationException($"{key} is not in the palette.");

    public static string BackgroundOf(WidgetStyle style, ThemeVariant theme) => style.Background ?? Named("Card", theme);

    public static string TextOf(WidgetStyle style, ThemeVariant theme)
    {
        if (style.Text is { } text)
        {
            return text;
        }

        return Named("Ink", ThemeOf(style, theme));
    }

    public static ThemeVariant ThemeOf(WidgetStyle style, ThemeVariant theme)
    {
        if (style.Model == WidgetModel.Numbers)
        {
            return ThemeVariant.Dark;
        }

        return style.Background is { } background
            ? Themes.MaxBy(option => Contrast.Ratio(Named("Ink", option), background))!
            : theme;
    }

    public static string PatternOf(WidgetStyle style, ThemeVariant theme) => style.PatternColor ?? TextOf(style, theme);

    public static string NumbersOf(WidgetStyle style) => style.Text ?? Named("Ink", ThemeVariant.Dark);

    public static string OutlineOf(string letters) => new[] { Named("Ground", ThemeVariant.Dark), Named("Card", ThemeVariant.Light) }
        .MaxBy(outline => Contrast.Ratio(letters, outline))!;

    public static bool AreReadable(WidgetStyle style) => style.Model == WidgetModel.Numbers
        ? Contrast.Ratio(NumbersOf(style), OutlineOf(NumbersOf(style))) >= Contrast.Minimum
        : Themes.All(theme => WorstRatio(style, theme) >= Contrast.Minimum);

    public static bool IsNeutral(WidgetStyle style) => style is { Background: null, Text: null, Opacity: 1 };

    private static double WorstRatio(WidgetStyle style, ThemeVariant theme)
    {
        var text = TextOf(style, theme);
        var background = (BackgroundOf(style, theme), style.Opacity);
        var plain = Contrast.WorstRatioThrough(text, background);
        return style.Pattern == WidgetPattern.Plain
            ? plain
            : Math.Min(plain, Contrast.WorstRatioThrough(text, background, (PatternOf(style, theme), style.PatternStrength)));
    }

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
