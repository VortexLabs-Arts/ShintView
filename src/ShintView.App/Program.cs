using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using ShintView.App.Desktop;
using ShintView.Windows.Desktop;
using Velopack;

namespace ShintView.App;

internal static class Program
{
    private const long MostBytesOfDrawingsKept = 16 << 20;

    [STAThread]
    private static void Main(string[] arguments)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            VelopackApp.Build()
                .OnBeforeUninstallFastCallback(ForgetEverything)
                .SetAutoApplyOnStartup(false)
                .Run();
            Run(arguments);
        }
    }

    [SupportedOSPlatform("windows10.0.17763")]
    private static void ForgetEverything(SemanticVersion version) => WindowsPreferences.ForgetEverything(DesktopHost.Folder);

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
            .With(new SkiaOptions { MaxGpuResourceSizeBytes = MostBytesOfDrawingsKept })
            .UseHarfBuzz()
            .StartWithClassicDesktopLifetime(arguments, ShutdownMode.OnExplicitShutdown);
    }
}
