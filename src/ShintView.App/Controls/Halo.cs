using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShintView.App.Theme;

namespace ShintView.App.Controls;

public sealed class Halo : AvaloniaObject
{
    public const double Width = 1.5;

    private static readonly (double Width, double Opacity)[] LetterEdges = [(3.25, 0.25), (2.5, 0.5), (Width, 1)];

    public static readonly AttachedProperty<bool> IsShownProperty =
        AvaloniaProperty.RegisterAttached<Halo, Control, bool>("IsShown", inherits: true);

    private Halo()
    {
    }

    public static bool GetIsShown(Control control) => control.GetValue(IsShownProperty);

    public static void SetIsShown(Control control, bool value) => control.SetValue(IsShownProperty, value);

    public static void DrawLetters(DrawingContext context, Geometry letters, IBrush? around)
    {
        if (around is not ISolidColorBrush { Color: var color })
        {
            return;
        }

        foreach (var (width, opacity) in LetterEdges)
        {
            context.DrawGeometry(null, new Pen(new SolidColorBrush(color, opacity), 2 * width, lineJoin: PenLineJoin.Round), letters);
        }
    }

    public static IBrush? Around(Control control, IBrush? brush) => GetIsShown(control) ? Around(brush) : null;

    public static IBrush? Around(IBrush? brush) => brush is ISolidColorBrush solid
        ? new SolidColorBrush(Color.Parse(WidgetColors.ReadableOn(solid.Color)))
        : null;
}
