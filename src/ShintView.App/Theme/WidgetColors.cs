using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using ShintView.Core.Alerts;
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

    public static bool AreReadable(WidgetStyle style) => style.Model switch
    {
        WidgetModel.Numbers => Contrast.Ratio(NumbersOf(style), OutlineOf(NumbersOf(style))) >= Contrast.Minimum,
        WidgetModel.Created => HardToRead(style).Count == 0,
        _ => Themes.All(theme => WorstRatio(style, theme) >= Contrast.Minimum),
    };

    public static IReadOnlyList<WidgetBlock> HardToRead(WidgetStyle style) =>
    [
        .. style.Design!.Blocks.Where(block => block.HasLetters && Themes.Any(theme =>
            RatioOf(style, block, block.Color ?? Named("Ink", ThemeOf(style, theme)), theme) < Contrast.Minimum)),
    ];

    public static bool CanWriteIn(WidgetStyle style, WidgetBlock block, AlertLevel level, ThemeVariant theme) =>
        RatioOf(style, block, Named($"State.{level}", theme), theme) >= Contrast.Minimum;

    public static bool IsNeutral(WidgetStyle style) => style is { Background: null, Text: null, Opacity: 1 };

    private static double RatioOf(WidgetStyle style, WidgetBlock block, string letters, ThemeVariant theme)
    {
        List<(string, double)> layers = [(BackgroundOf(style, theme), style.Opacity)];
        if (style.Pattern != WidgetPattern.Plain)
        {
            layers.Add((PatternOf(style, theme), style.PatternStrength));
        }

        foreach (var below in style.Design!.Blocks.TakeWhile(other => other.Id != block.Id))
        {
            var isBehind = below.Area.Contains(block.Area.X + (block.Area.Width / 2), block.Area.Y + (block.Area.Height / 2));
            if (isBehind && below.Kind == BlockKind.Picture)
            {
                layers.Clear();
            }
            else if (isBehind && below.Kind == BlockKind.Shape)
            {
                layers.Add((below.Color ?? Named("Ink", ThemeOf(style, theme)), below.Opacity));
            }
        }

        return Contrast.WorstRatioThrough(letters, block.Opacity, [.. layers]);
    }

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
