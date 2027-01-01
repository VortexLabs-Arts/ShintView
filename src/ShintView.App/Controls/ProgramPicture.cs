using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;

namespace ShintView.App.Controls;

public sealed class ProgramPicture : TemplatedControl
{
    public static readonly StyledProperty<string?> InitialProperty =
        AvaloniaProperty.Register<ProgramPicture, string?>(nameof(Initial));

    public static readonly StyledProperty<Bitmap?> PictureProperty =
        AvaloniaProperty.Register<ProgramPicture, Bitmap?>(nameof(Picture));

    public string? Initial
    {
        get => GetValue(InitialProperty);
        set => SetValue(InitialProperty, value);
    }

    public Bitmap? Picture
    {
        get => GetValue(PictureProperty);
        set => SetValue(PictureProperty, value);
    }
}
