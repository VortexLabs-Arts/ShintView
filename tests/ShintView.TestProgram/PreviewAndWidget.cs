using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ShintView.App;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.TestProgram;

internal static class PreviewAndWidget
{
    private const int Gap = 40;

    public static void Run(string model, bool isDark) => AppBuilder
        .Configure(() => new App.App { Start = _ => Show(StyleOf(model), isDark) })
        .UseWin32()
        .UseSkia()
        .UseHarfBuzz()
        .StartWithClassicDesktopLifetime([], Avalonia.Controls.ShutdownMode.OnExplicitShutdown);

    private static WidgetStyle StyleOf(string model)
    {
        if (model != "every look")
        {
            return WidgetTemplates.All().Single(template => template.Name.Value == model).Style;
        }

        var design = new WidgetDesign();
        foreach (var look in Enum.GetValues<PieceLook>())
        {
            var value = Enum.GetValues<PieceValue>().First(value => Catalogue.LooksOf(value).Contains(look));
            design = design.Add(Catalogue.Create(value, look)) ?? design;
        }

        return WidgetTemplates.Blank with { Design = design, Pattern = WidgetPattern.Dots, Opacity = 0.7, Rounding = 16 };
    }

    private static OpenUntilStopped Show(WidgetStyle style, bool isDark)
    {
        Avalonia.Application.Current!.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
        var preview = new WidgetView { DataContext = Example(style) };
        Canvas.SetLeft(preview, Gap);
        Canvas.SetTop(preview, Gap);
        var desk = new Window
        {
            Title = "Preview",
            WindowDecorations = Avalonia.Controls.WindowDecorations.None,
            WindowState = WindowState.FullScreen,
            Background = new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x5B, 0x7C, 0x99)),
            Content = new Canvas { Children = { preview } },
        };
        var widget = new WidgetWindow { DataContext = Example(style) };
        desk.Show();
        widget.Show();
        DispatcherTimer.RunOnce(() => widget.Position = desk.PointToScreen(new Avalonia.Point((2 * Gap) + preview.Bounds.Width, Gap)), TimeSpan.FromSeconds(1));
        DispatcherTimer.RunOnce(() => desk.Title = $"Ready {Describe(desk.PointToScreen(new Avalonia.Point(Gap, Gap)))} {Describe(widget.Position)} {preview.Bounds.Width} {preview.Bounds.Height} {desk.RenderScaling}", TimeSpan.FromSeconds(2));
        return new OpenUntilStopped();
    }

    private static string Describe(PixelPoint point) => $"{point.X} {point.Y}";

    private static WidgetViewModel Example(WidgetStyle style)
    {
        var widget = new WidgetViewModel(style, MeasureThresholds.Defaults);
        WidgetExample.High.ShowIn(widget);
        return widget;
    }

    private sealed class OpenUntilStopped : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
