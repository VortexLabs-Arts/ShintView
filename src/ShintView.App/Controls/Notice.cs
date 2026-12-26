using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace ShintView.App.Controls;

public sealed class Notice : ContentControl
{
    public static readonly StyledProperty<string?> TextProperty =
        TextBlock.TextProperty.AddOwner<Notice>();

    public static readonly StyledProperty<ICommand?> DismissProperty =
        AvaloniaProperty.Register<Notice, ICommand?>(nameof(Dismiss));

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public ICommand? Dismiss
    {
        get => GetValue(DismissProperty);
        set => SetValue(DismissProperty, value);
    }
}
