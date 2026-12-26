using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShintView.App.Theme;

namespace ShintView.App.Controls;

public sealed class Halo : AvaloniaObject
{
    public const double Width = 1.5;

    public static readonly AttachedProperty<bool> IsShownProperty =
        AvaloniaProperty.RegisterAttached<Halo, Control, bool>("IsShown", inherits: true);

    private Halo()
    {
    }

    public static bool GetIsShown(Control control) => control.GetValue(IsShownProperty);

    public static void SetIsShown(Control control, bool value) => control.SetValue(IsShownProperty, value);

    public static IBrush? Around(Control control, IBrush? brush) => GetIsShown(control) ? Around(brush) : null;

    public static IBrush? Around(IBrush? brush) => brush is ISolidColorBrush solid
        ? new SolidColorBrush(Color.Parse(WidgetColors.ReadableOn(solid.Color)))
        : null;
}
