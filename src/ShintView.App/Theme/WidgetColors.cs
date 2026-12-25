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

        return style.Background is { } background
            ? Themes.Select(option => Named("Ink", option)).MaxBy(ink => Contrast.Ratio(ink, background))!
            : Named("Ink", theme);
    }

    public static bool AreReadable(WidgetStyle style) => Themes.All(theme =>
        Contrast.WorstRatioThrough(TextOf(style, theme), BackgroundOf(style, theme), style.Opacity) >= Contrast.Minimum);

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
