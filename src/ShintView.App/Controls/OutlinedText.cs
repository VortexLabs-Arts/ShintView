using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using ShintView.Core.Alerts;

namespace ShintView.App.Controls;

public sealed class OutlinedText : Control
{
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
            Halo.DrawLetters(context, _letters, Outline);
            context.DrawGeometry(Foreground, null, _letters);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var text = Format(Text ?? "");
        var height = Math.Ceiling(text.Height);
        var digit = Format("0").BuildGeometry(default)?.Bounds.Center.Y ?? height / 2;
        _letters = text.BuildGeometry(new Point(Halo.Width, Halo.Width + (height / 2) - digit));
        return new Size(Math.Ceiling(text.WidthIncludingTrailingWhitespace), height).Inflate(new Thickness(Halo.Width));
    }

    private FormattedText Format(string content)
    {
        var typeface = new Typeface(
            GetValue(TextElement.FontFamilyProperty), weight: GetValue(TextElement.FontWeightProperty));
        var text = new FormattedText(
            content,
            System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            GetValue(TextElement.FontSizeProperty),
            Foreground);
        text.SetFontFeatures([FontFeature.Parse("tnum")]);
        return text;
    }
}
