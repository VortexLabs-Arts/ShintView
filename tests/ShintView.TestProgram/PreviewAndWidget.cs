using System.Runtime.InteropServices;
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

internal static partial class PreviewAndWidget
{
    private const string Looks = "looks ";
    private const int LooksTogether = 9;
    private const int Gap = 8;
    private const int UsualDpi = 96;
    private const uint ZoomChanged = 0x02E0;

    public static void Run(string model, bool isDark, int percent) => AppBuilder
        .Configure(() => new App.App { Start = _ => Show(StyleOf(model), isDark, percent) })
        .UseWin32()
        .UseSkia()
        .UseHarfBuzz()
        .StartWithClassicDesktopLifetime([], Avalonia.Controls.ShutdownMode.OnExplicitShutdown);

    private static WidgetStyle StyleOf(string model)
    {
        if (!model.StartsWith(Looks, StringComparison.Ordinal))
        {
            return WidgetTemplates.All().Single(template => template.Name.Value == model).Style;
        }

        var design = new WidgetDesign();
        var part = int.Parse(model[Looks.Length..], null) - 1;
        foreach (var look in Enum.GetValues<PieceLook>().Chunk(LooksTogether).ElementAt(part))
        {
            var value = Enum.GetValues<PieceValue>().First(value => Catalogue.LooksOf(value).Contains(look));
            design = design.Add(Catalogue.Create(value, look)) ?? throw new InvalidOperationException($"No room for {look}.");
        }

        return WidgetTemplates.Blank with { Design = design, Pattern = WidgetPattern.Dots, Opacity = 0.7, Rounding = 16 };
    }

    private static OpenUntilStopped Show(WidgetStyle style, bool isDark, int percent)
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
        ChangeZoom(desk, percent);
        ChangeZoom(widget, percent);
        DispatcherTimer.RunOnce(() => widget.Position = desk.PointToScreen(new Avalonia.Point((2 * Gap) + preview.Bounds.Width, Gap)), TimeSpan.FromSeconds(1));
        DispatcherTimer.RunOnce(() => desk.Title = $"Ready {Describe(desk.PointToScreen(new Avalonia.Point(Gap, Gap)))} {Describe(widget.Position)} {preview.Bounds.Width} {preview.Bounds.Height} {desk.RenderScaling}", TimeSpan.FromSeconds(2));
        return new OpenUntilStopped();
    }

    private static unsafe void ChangeZoom(Window window, int percent)
    {
        var scale = percent / 100.0;
        if (window.RenderScaling == scale)
        {
            return;
        }

        var size = window.WindowState == WindowState.FullScreen
            ? PixelSize.FromSize(window.ClientSize, window.RenderScaling)
            : PixelSize.FromSize(window.ClientSize, scale);
        var place = window.Position;
        var area = stackalloc int[] { place.X, place.Y, place.X + size.Width, place.Y + size.Height };
        var dpi = (int)(UsualDpi * scale);
        SendMessage(window.TryGetPlatformHandle()!.Handle, ZoomChanged, dpi | (dpi << 16), (nint)area);
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint first, nint second);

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
