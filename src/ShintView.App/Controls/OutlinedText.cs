using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using ShintView.Core.Alerts;

namespace ShintView.App.Controls;

public sealed class OutlinedText : Control
{
    private const double OutlineWidth = 1.5;

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<OutlinedText, string?>(nameof(Text));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<OutlinedText>();

    public static readonly StyledProperty<IBrush?> OutlineProperty =
        AvaloniaProperty.Register<OutlinedText, IBrush?>(nameof(Outline));

    public static readonly StyledProperty<AlertLevel> LevelProperty =
        AvaloniaProperty.Register<OutlinedText, AlertLevel>(nameof(Level));

    private Geometry? _letters;

    static OutlinedText()
    {
        AffectsRender<OutlinedText>(ForegroundProperty, OutlineProperty);
        AffectsMeasure<OutlinedText>(
            TextProperty, TextElement.FontFamilyProperty, TextElement.FontSizeProperty, TextElement.FontWeightProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<OutlinedText>(false);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public IBrush? Outline
    {
        get => GetValue(OutlineProperty);
        set => SetValue(OutlineProperty, value);
    }

    public AlertLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (_letters is not null)
        {
            context.DrawGeometry(null, new Pen(Outline, 2 * OutlineWidth, lineJoin: PenLineJoin.Round), _letters);
            context.DrawGeometry(Foreground, null, _letters);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var typeface = new Typeface(
            GetValue(TextElement.FontFamilyProperty), weight: GetValue(TextElement.FontWeightProperty));
        var text = new FormattedText(
            Text ?? "",
            System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            GetValue(TextElement.FontSizeProperty),
            Foreground);
        text.SetFontFeatures([FontFeature.Parse("tnum")]);
        _letters = text.BuildGeometry(new Point(OutlineWidth, OutlineWidth));
        return new Size(Math.Ceiling(text.WidthIncludingTrailingWhitespace), Math.Ceiling(text.Height)).Inflate(new Thickness(OutlineWidth));
    }
}
