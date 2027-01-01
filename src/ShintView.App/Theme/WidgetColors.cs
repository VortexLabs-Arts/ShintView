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
    public static readonly IReadOnlyList<ThemeVariant> Themes = [ThemeVariant.Dark, ThemeVariant.Light];

    private const double SmallestDifference = 1.8;

    private static readonly AlertLevel[] Levels = Enum.GetValues<AlertLevel>();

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
        if (HasOutline(style))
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
        WidgetModel.Numbers => IsReadableOutlined(NumbersOf(style)),
        WidgetModel.Created => HardToRead(style).Count == 0,
        _ when style.HasNoBackground => IsReadableOutlined(NumbersOf(style)),
        _ => Themes.All(theme => WorstRatio(style, theme) >= Contrast.Minimum),
    };

    public static IReadOnlyList<WidgetPiece> HardToRead(WidgetStyle style) =>
        [.. style.Design!.Pieces.Where(piece => Themes.Any(theme => IsHardToRead(style, piece, theme)))];

    public static bool CanWriteIn(WidgetStyle style, AlertLevel level, ThemeVariant theme) =>
        Through(style, StateOf(style, level, theme), theme) >= Contrast.Minimum;

    public static IReadOnlyList<AlertLevel> HardToSee(WidgetStyle style) =>
    [
        .. Levels.Where(level => (level != AlertLevel.Calm || style.Design!.States.Calm is not null)
            && Themes.Any(theme => Through(style, StateOf(style, level, theme), theme) < SmallestDifference)),
    ];

    public static (AlertLevel First, AlertLevel Second)? Alike(WidgetStyle style)
    {
        const double closest = 0.07;
        foreach (var first in Levels)
        {
            foreach (var second in Levels.Where(level => level > first))
            {
                if (Themes.Any(theme => Contrast.Distance(StateOf(style, first, theme), StateOf(style, second, theme)) < closest))
                {
                    return (first, second);
                }
            }
        }

        return null;
    }

    public static string StateOf(WidgetStyle style, AlertLevel level, ThemeVariant theme) =>
        style.Design!.States.Of(level) ?? Named($"State.{level}", ThemeOf(style, theme));

    public static bool IsFaint(WidgetStyle style, Color drawing, ThemeVariant theme) => Through(style, Hex(drawing), theme) < SmallestDifference;

    public static string ReadableOn(Color color) => OutlineOf(Hex(color));

    public static bool HasOutline(WidgetStyle style) => style.HasNoBackground || style.Model == WidgetModel.Numbers;

    public static bool IsNeutral(WidgetStyle style) => style is { Background: null, Text: null, Opacity: 1 };

    private static bool IsReadableOutlined(string letters) => Contrast.Ratio(letters, OutlineOf(letters)) >= Contrast.Minimum;

    private static bool IsHardToRead(WidgetStyle style, WidgetPiece piece, ThemeVariant theme)
    {
        var ink = Named("Ink", ThemeOf(style, theme));
        var drawing = piece.Drawing ?? ink;
        var track = (drawing, piece.Look == PieceLook.Calendar ? 0.12 : 0);
        return piece.Settings.HasFlag(PieceSettings.Letters) && Through(style, piece.Letters ?? ink, theme, track) < Contrast.Minimum;
    }

    private static double Through(WidgetStyle style, string color, ThemeVariant theme, (string, double)? above = null)
    {
        if (style.HasNoBackground)
        {
            return Contrast.Ratio(color, OutlineOf(color));
        }

        List<(string, double)> layers = [(BackgroundOf(style, theme), style.Opacity)];
        if (style.Pattern != WidgetPattern.Plain)
        {
            layers.Add((PatternOf(style, theme), style.PatternStrength));
        }

        if (above is { } layer)
        {
            layers.Add(layer);
        }

        return Contrast.WorstRatioThrough(color, [.. layers]);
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
