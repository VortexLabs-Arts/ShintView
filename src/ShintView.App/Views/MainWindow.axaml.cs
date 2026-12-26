using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Activated += async (_, _) => await ((DataContext as ShellViewModel)?.Disk.ForgetUninstalledAsync() ?? Task.CompletedTask);
    }

    public void FitInto(Size area)
    {
        var scale = Math.Min(1, Math.Min(area.Width / MinWidth, area.Height / MinHeight));
        if (scale < 1)
        {
            Scaler.LayoutTransform = new ScaleTransform(scale, scale);
            MinWidth *= scale;
            MinHeight *= scale;
        }

        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height);
    }
}
