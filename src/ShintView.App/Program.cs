using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using ShintView.App.Desktop;
using ShintView.Windows.Desktop;

namespace ShintView.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] arguments)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            Run(arguments);
        }
    }

    [SupportedOSPlatform("windows10.0.17763")]
    private static void Run(string[] arguments)
    {
        using var instance = SingleInstance.TryStart();
        if (instance is null)
        {
            return;
        }

        AppBuilder.Configure(() => new App { Start = lifetime => new DesktopHost(lifetime, instance) })
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .StartWithClassicDesktopLifetime(arguments, ShutdownMode.OnExplicitShutdown);
    }
}
