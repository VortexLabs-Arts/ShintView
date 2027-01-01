using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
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

    private static double Ratio(string text, string background, ThemeVariant theme) =>
        Contrast.Ratio(WidgetColors.Named(text, theme), WidgetColors.Named(background, theme));

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}\b|\bColors\.(?!Transparent)|\bBrushes\.(?!Transparent)|Color\.FromA?Rgb")]
    private static partial Regex WrittenColor();
}
