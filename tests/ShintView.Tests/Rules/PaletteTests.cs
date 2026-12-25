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

    private static double Ratio(string text, string background, ThemeVariant theme) =>
        Contrast.Ratio(WidgetColors.Named(text, theme), WidgetColors.Named(background, theme));

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}\b|\bColors\.(?!Transparent)|\bBrushes\.(?!Transparent)|Color\.FromA?Rgb")]
    private static partial Regex WrittenColor();
}
