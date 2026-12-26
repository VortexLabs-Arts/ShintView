using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace ShintView.App.Theme;

public static class Backdrops
{
    private static readonly Lazy<Bitmap> Photo = new(() => new Bitmap(AssetLoader.Open(new Uri("avares://ShintView/Assets/Backdrop.jpg"))));

    public static IBrush At(int index) => index switch
    {
        0 => new SolidColorBrush(Color.Parse(WidgetColors.Named("Hover", ThemeVariant.Light))),
        1 => new SolidColorBrush(Color.Parse(WidgetColors.Named("Ground", ThemeVariant.Dark))),
        _ => new ImageBrush(Photo.Value) { Stretch = Stretch.UniformToFill },
    };

    public static int For(ThemeVariant theme) => theme == ThemeVariant.Light ? 0 : 1;
}
