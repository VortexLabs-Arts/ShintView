using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace ShintView.App.Controls;

public static class FromTop
{
    public static readonly AttachedProperty<object?> WhenProperty = AvaloniaProperty.RegisterAttached<Control, object?>("When", typeof(FromTop));

    static FromTop() => WhenProperty.Changed.AddClassHandler<Control>((control, _) =>
        control.FindDescendantOfType<ScrollViewer>(includeSelf: true)?.ScrollToHome());

    public static object? GetWhen(Control control) => control.GetValue(WhenProperty);

    public static void SetWhen(Control control, object? value) => control.SetValue(WhenProperty, value);
}
