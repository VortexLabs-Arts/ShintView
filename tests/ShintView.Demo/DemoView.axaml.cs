using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Languages;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Demo;

public sealed partial class DemoView : UserControl
{
    private static readonly Size SmallestLayout = new(1024, 640);

    public DemoView()
    {
        InitializeComponent();
        Texts.Current.Use(Localizer.French);
        var shell = new ShellViewModel(
            new Preferences(new AppSettings { HasFinishedWelcome = true }),
            new AppServices(
                new SamplePrograms(), new SampleDiskActions(), new SampleSounds(), new SampleIcons(), new SampleUpdates(), new SampleHardware()));
        var pages = shell.Navigation.Where(item => item.Page == shell.Widget || item.Page == shell.Components).Reverse().ToArray();
        shell.Current = pages[0];
        Pages.ItemsSource = pages;
        DataContext = shell;
        Language.Click += (_, _) => Texts.Current.Use(Texts.Current.Language == Localizer.French ? Localizer.English : Localizer.French);
        Look.Click += (_, _) => Application.Current!.RequestedThemeVariant =
            ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var scale = Math.Min(1, Math.Min(e.NewSize.Width / SmallestLayout.Width, e.NewSize.Height / SmallestLayout.Height));
        Scaler.LayoutTransform = scale is > 0 and < 1 ? new ScaleTransform(scale, scale) : null;
    }
}
