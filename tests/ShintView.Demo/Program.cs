using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using ShintView.Demo;

[assembly: SupportedOSPlatform("browser")]

await AppBuilder.Configure<ShintView.App.App>()
    .With(new FontManagerOptions { DefaultFamilyName = "avares://ShintView/Assets/Fonts#Inter" })
    .StartBrowserAppAsync("out");
if (Application.Current?.ApplicationLifetime is ISingleViewApplicationLifetime page)
{
    page.MainView = new DemoView();
}
