using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;

namespace ShintView.App.Controls;

public sealed class PieceLayer : Control
{
    public static readonly StyledProperty<WidgetStyle?> WidgetStyleProperty =
        AvaloniaProperty.Register<PieceLayer, WidgetStyle?>(nameof(WidgetStyle));

    public static readonly StyledProperty<PieceReading?> ReadingProperty =
        AvaloniaProperty.Register<PieceLayer, PieceReading?>(nameof(Reading));

    public static readonly AttachedProperty<bool> IsSketchProperty =
        AvaloniaProperty.RegisterAttached<PieceLayer, Control, bool>("IsSketch", inherits: true);

    private readonly PiecePainter _painter;

    static PieceLayer()
    {
        AffectsRender<PieceLayer>(WidgetStyleProperty, ReadingProperty, TextElement.ForegroundProperty, Halo.IsShownProperty, IsSketchProperty);
        AffectsMeasure<PieceLayer>(WidgetStyleProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<PieceLayer>(false);
    }

    public PieceLayer() => _painter = new PiecePainter(this);

    public WidgetStyle? WidgetStyle
    {
        get => GetValue(WidgetStyleProperty);
        set => SetValue(WidgetStyleProperty, value);
    }

    public PieceReading? Reading
    {
        get => GetValue(ReadingProperty);
        set => SetValue(ReadingProperty, value);
    }

    public static bool GetIsSketch(Control control) => control.GetValue(IsSketchProperty);

    public static void SetIsSketch(Control control, bool value) => control.SetValue(IsSketchProperty, value);

    public override void Render(DrawingContext context)
    {
        if (WidgetStyle is not { Design: { } design } style || Reading is not { } reading)
        {
            return;
        }

        _painter.Start();
        foreach (var piece in design.Pieces)
        {
            foreach (var mark in PieceLayout.Of(piece, reading))
            {
                _painter.Draw(context, style, piece, mark);
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        WidgetStyle?.Design is { } design ? new Size(design.Width, design.Height) : default;
}
