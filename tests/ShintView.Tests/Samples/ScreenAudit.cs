using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;
using ShintView.App.Controls;
using ShintView.Core.Design;

namespace ShintView.Tests.Samples;

public static class ScreenAudit
{
    private static readonly string[] StateBrushes = ["State.Calm", "State.Watch", "State.High", "State.Critical"];

    public static void Check(Window window, string screen)
    {
        var texts = window.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(text.Text))
            .ToArray();
        Assert.True(texts.Length > 0 || window.GetVisualDescendants().OfType<OutlinedText>().Any(), $"{screen} is empty");
        Assert.All(texts, text => CheckText(window, text, screen));
        Assert.All(texts, text => CheckIsInside(text, $"{screen}: \"{text.Text}\""));
        Assert.All(texts, text => Assert.True(
            text.GetVisualParent() is not StackPanel row || text.Bounds.Right <= row.Bounds.Width + 1, $"{screen}: \"{text.Text}\" covers its neighbour"));
        var controls = window.GetVisualDescendants().OfType<Control>()
            .Where(control => control is Button or ListBoxItem or ComboBox or Slider && control.IsEffectivelyVisible);
        Assert.All(controls, control => CheckIsInside(control, $"{screen}: {control}"));
        CheckStatesHaveWords(window, screen);
        Assert.All(window.GetVisualDescendants().OfType<OutlinedText>().Where(text => text.IsEffectivelyVisible), text => Assert.True(
            text.FindAncestorOfType<App.Views.WidgetView>()?.DataContext is App.ViewModels.WidgetViewModel { IsNumbers: true },
            $"{screen}: colored digits outside the \"numbers only\" widget"));
        Assert.True(
            window.GetVisualDescendants().OfType<Button>().Count(IsActivePrimary) <= 1,
            $"{screen}: more than one main button");
    }

    private static bool IsActivePrimary(Button button) =>
        button.Classes.Contains("primary") && button.IsEffectivelyVisible && button.IsEffectivelyEnabled;

    private static void CheckText(Window window, TextBlock text, string screen)
    {
        var where = $"{screen}: \"{text.Text}\"";
        var color = Assert.IsAssignableFrom<ISolidColorBrush>(text.Foreground).Color;
        Assert.DoesNotContain(StateBrushes, key => ColorOf(window, key) == color);

        if (!text.Classes.Contains("trim"))
        {
            Assert.False(text.TextLayout.TextLines.Any(line => line.HasCollapsed), $"{where} is cut");
            var needed = text.TextLayout.WidthIncludingTrailingWhitespace;
            Assert.True(needed <= text.Bounds.Width + 1, $"{where} needs {needed:0} but has {text.Bounds.Width:0}");
        }

        if (IsSwatchException(text))
        {
            return;
        }

        if (Halo.GetIsShown(text))
        {
            Assert.IsType<HaloText>(text);
            var outline = Assert.IsAssignableFrom<ISolidColorBrush>(Halo.Around(text, text.Foreground)).Color;
            Assert.True(Contrast.Ratio(Hex(color), Hex(outline)) >= Contrast.Minimum, $"{where} has a faint outline");
            return;
        }

        var background = BackgroundOf(text, window);
        var ratio = Contrast.Ratio(Hex(color), Hex(background));
        Assert.True(ratio >= Contrast.Minimum, $"{where} has a contrast of {ratio:0.00}");
    }

    private static void CheckIsInside(Control control, string name)
    {
        var frame = control.FindAncestorOfType<ScrollContentPresenter>() ?? (Visual)TopLevel.GetTopLevel(control)!;
        var start = control.TranslatePoint(default, frame)!.Value.X;
        var end = control.TranslatePoint(new Point(control.Bounds.Width, 0), frame)!.Value.X;
        Assert.True(start >= -1 && end <= frame.Bounds.Width + 1, $"{name} is outside its frame ({start:0} to {end:0} in {frame.Bounds.Width:0})");
    }

    private static bool IsSwatchException(TextBlock text) =>
        text.FindAncestorOfType<App.Views.WidgetView>()?.DataContext is App.ViewModels.WidgetViewModel { Style.Text: not null };

    private static void CheckStatesHaveWords(Window window, string screen)
    {
        var icons = window.GetVisualDescendants().OfType<StateIcon>().Where(icon => icon.IsEffectivelyVisible);
        Assert.All(icons, icon => Assert.True(
            icon.GetVisualParent()!.GetVisualDescendants().Any(text => text is TextBlock or OutlinedText && text.IsEffectivelyVisible),
            $"{screen}: a state icon has no text next to it"));
    }

    private static Color BackgroundOf(Visual visual, Window window)
    {
        for (var current = visual.GetVisualParent(); current is not null; current = current.GetVisualParent())
        {
            var brush = current switch
            {
                Border border => border.Background,
                ContentPresenter presenter => presenter.Background,
                Panel panel => panel.Background,
                _ => null,
            };
            if (brush is ISolidColorBrush { Color.A: 255, Opacity: 1 } solid)
            {
                return solid.Color;
            }
        }

        return Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color;
    }

    private static Color ColorOf(Window window, string key) =>
        window.TryFindResource(key, window.ActualThemeVariant, out var value) && value is ISolidColorBrush brush
            ? brush.Color
            : throw new InvalidOperationException(key);

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
