using Avalonia;
using Avalonia.Controls;

namespace ShintView.App.Views;

public sealed partial class EnlargeButton : Button
{
    public static readonly StyledProperty<bool> IsEnlargedProperty =
        AvaloniaProperty.Register<EnlargeButton, bool>(nameof(IsEnlarged));

    public EnlargeButton() => InitializeComponent();

    public bool IsEnlarged
    {
        get => GetValue(IsEnlargedProperty);
        set => SetValue(IsEnlargedProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Button);
}
