using Avalonia;
using Avalonia.Headless;
using ShintView.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApplication))]

namespace ShintView.Tests;

public static class TestApplication
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
        .UseSkia()
        .UseHarfBuzz()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
