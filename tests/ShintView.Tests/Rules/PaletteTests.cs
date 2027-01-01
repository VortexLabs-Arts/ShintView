using System.Numerics;
using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using ShintView.App.Controls;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Design;
using ShintView.Core.Disk;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed partial class PaletteTests
{
    private static readonly ThemeVariant[] Themes = [ThemeVariant.Dark, ThemeVariant.Light];

    [Fact]
    public void ColorsAreWrittenOnlyInThePalette()
    {
        var others = Repository.SourceFiles.Where(file => Path.GetFileName(file) != "Palette.axaml");
        Assert.All(others, file => Assert.DoesNotMatch(WrittenColor(), File.ReadAllText(file)));
    }

    [AvaloniaTheory]
    [InlineData("Ink", "Ground")]
    [InlineData("Ink", "Card")]
    [InlineData("Ink", "Hover")]
    [InlineData("InkSoft", "Ground")]
    [InlineData("InkSoft", "Card")]
    [InlineData("InkSoft", "Hover")]
    [InlineData("Accent", "Ground")]
    [InlineData("Accent", "Card")]
    [InlineData("OnInk", "Ink")]
    public void TextsAndLinksAreReadable(string text, string background) => Assert.All(Themes, theme =>
        Assert.True(Ratio(text, background, theme) >= Contrast.Minimum, $"{text} on {background}, {theme}: {Ratio(text, background, theme):0.00}"));

    [AvaloniaFact]
    public void NamesAreReadableOnEveryMapColor() => Assert.All(Themes, theme =>
        Assert.All(Enum.GetValues<FileCategory>(), category =>
            Assert.True(Ratio("Ink", $"Map.{category}", theme) >= Contrast.Minimum, $"{category}, {theme}")));

    [AvaloniaFact]
    public void NamesStayReadableOnTheFaintestTiles() => Assert.All(Themes, theme =>
        Assert.All(Enum.GetValues<FileCategory>(), category =>
        {
            var tile = Blend(WidgetColors.Named($"Map.{category}", theme), WidgetColors.Named("Hover", theme), DiskMap.FaintestColor);
            Assert.True(Contrast.Ratio(WidgetColors.Named("Ink", theme), tile) >= Contrast.Minimum, $"{category}, {theme}");
        }));

    [AvaloniaFact]
    public void TwoMapColorsAreNeverAlike() => Assert.All(Themes, theme =>
    {
        var colors = Enum.GetValues<FileCategory>().Select(category => (category, Place: PerceivedPlace($"Map.{category}", theme))).ToArray();
        var pairs = colors.SelectMany((first, index) => colors.Skip(index + 1).Select(second => (first, second)));
        Assert.All(pairs, pair => Assert.True(
            Vector3.Distance(pair.first.Place, pair.second.Place) >= 0.08f, $"{pair.first.category} and {pair.second.category}, {theme}"));
    });

    [Fact]
    public void ContrastMatchesTheKnownExtremes()
    {
        Assert.Equal(21, Contrast.Ratio("#000000", "#FFFFFF"), 3);
        Assert.Equal(1, Contrast.Ratio("#777777", "#777777"), 3);
    }

    [AvaloniaFact]
    public void EveryWidgetBackgroundIsReadableWithAutomaticText() => Assert.All(WidgetEditorViewModel.Backgrounds, choice =>
        Assert.True(WidgetColors.AreReadable(WidgetStyle.Default with { Background = choice.Color })));

    [AvaloniaFact]
    public void ATransparentWidgetIsReportedAsHardToRead() =>
        Assert.False(WidgetColors.AreReadable(WidgetStyle.Default with { Opacity = 0.3 }));

    [AvaloniaFact]
    public void AStrongPatternIsReportedAsHardToRead()
    {
        var style = WidgetStyle.Default with { Background = "#FFFFFF", Text = "#565D66", Pattern = WidgetPattern.Lines, PatternColor = "#1B1E22" };
        Assert.True(WidgetColors.AreReadable(style with { PatternStrength = 0.1 }));
        Assert.False(WidgetColors.AreReadable(style with { PatternStrength = 0.5 }));
        Assert.True(WidgetColors.AreReadable(style with { PatternStrength = 0.5, Pattern = WidgetPattern.Plain }));
    }

    [AvaloniaFact]
    public void DigitsAreReadableOnTheirOutlineWithEveryStateColor() => Assert.All(
        ["Ink", "State.Calm", "State.Watch", "State.High", "State.Critical"],
        key => Assert.True(Ratio(key, "Ground", ThemeVariant.Dark) >= Contrast.Minimum, key));

    [AvaloniaTheory]
    [InlineData("#FDFDFC", "Ground")]
    [InlineData("#1A1D20", "Card")]
    [InlineData("#2B3A4A", "Card")]
    public void LettersOnlyGetTheOutlineThatContrasts(string letters, string outline)
    {
        var expected = WidgetColors.Named(outline, outline == "Ground" ? ThemeVariant.Dark : ThemeVariant.Light);
        Assert.Equal(expected, WidgetColors.OutlineOf(letters));
        Assert.True(WidgetColors.AreReadable(new WidgetStyle { Model = WidgetModel.Numbers, Text = letters, Opacity = 0.2 }));
    }

    private static string Blend(string above, string below, double opacity)
    {
        var (first, second) = (Color.Parse(above), Color.Parse(below));
        byte Mix(byte a, byte b) => (byte)Math.Round((a * opacity) + (b * (1 - opacity)));
        return $"#{Mix(first.R, second.R):X2}{Mix(first.G, second.G):X2}{Mix(first.B, second.B):X2}";
    }

    /// <summary>The color in Oklab, where equal distances look equally different.</summary>
    private static Vector3 PerceivedPlace(string key, ThemeVariant theme)
    {
        var color = Color.Parse(WidgetColors.Named(key, theme));
        var (r, g, b) = (Linear(color.R), Linear(color.G), Linear(color.B));
        var l = MathF.Cbrt((0.4122f * r) + (0.5363f * g) + (0.0514f * b));
        var m = MathF.Cbrt((0.2119f * r) + (0.6807f * g) + (0.1074f * b));
        var s = MathF.Cbrt((0.0883f * r) + (0.2817f * g) + (0.6300f * b));
        return new Vector3(
            (0.2105f * l) + (0.7936f * m) - (0.0041f * s),
            (1.9780f * l) - (2.4286f * m) + (0.4506f * s),
            (0.0259f * l) + (0.7828f * m) - (0.8087f * s));

        static float Linear(byte part) => part / 255f is var x && x <= 0.04045f ? x / 12.92f : MathF.Pow((x + 0.055f) / 1.055f, 2.4f);
    }

    private static double Ratio(string text, string background, ThemeVariant theme) =>
        Contrast.Ratio(WidgetColors.Named(text, theme), WidgetColors.Named(background, theme));

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}\b|\bColors\.(?!Transparent)|\bBrushes\.(?!Transparent)|Color\.FromA?Rgb")]
    private static partial Regex WrittenColor();
}
