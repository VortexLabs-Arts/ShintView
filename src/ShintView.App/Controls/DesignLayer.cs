using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.App.Controls;

public sealed class DesignLayer : Control
{
    private const double Sample = 100;
    private const double Faint = 0.24;

    public static readonly StyledProperty<WidgetStyle?> WidgetStyleProperty =
        AvaloniaProperty.Register<DesignLayer, WidgetStyle?>(nameof(WidgetStyle));

    public static readonly StyledProperty<WidgetReading?> ReadingProperty =
        AvaloniaProperty.Register<DesignLayer, WidgetReading?>(nameof(Reading));

    private readonly Dictionary<byte[], Bitmap?> _pictures = [];

    static DesignLayer()
    {
        AffectsRender<DesignLayer>(WidgetStyleProperty, ReadingProperty, TextElement.ForegroundProperty);
        AffectsMeasure<DesignLayer>(WidgetStyleProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<DesignLayer>(false);
    }

    public WidgetStyle? WidgetStyle
    {
        get => GetValue(WidgetStyleProperty);
        set => SetValue(WidgetStyleProperty, value);
    }

    public WidgetReading? Reading
    {
        get => GetValue(ReadingProperty);
        set => SetValue(ReadingProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (WidgetStyle is not { Design: { } design } || Reading is not { } reading)
        {
            return;
        }

        foreach (var block in design.Blocks)
        {
            using (context.PushOpacity(block.Opacity))
            {
                Draw(context, block, reading);
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        WidgetStyle?.Design is { } design ? new Size(design.Width, design.Height) : default;

    private void Draw(DrawingContext context, WidgetBlock block, WidgetReading reading)
    {
        var area = new Rect(block.Area.X, block.Area.Y, block.Area.Width, block.Area.Height);
        var line = reading.Of(block.Measure);
        var state = block.HasMeasure ? line?.Measure.Level ?? AlertLevel.Calm : reading.Level;
        var level = block.FollowsState ? state : AlertLevel.Calm;
        var ink = InkOf(block);
        var fill = level == AlertLevel.Calm ? ink : StateBrush(level);
        switch (block.Kind)
        {
            case BlockKind.Number:
                DrawLetters(context, block, area, line?.Digits ?? "", Texts.Format.Percent(100), level);
                break;
            case BlockKind.Words:
                var words = WordsOf(block, reading);
                DrawLetters(context, block, area, words, words, level);
                break;
            case BlockKind.Bar:
                DrawBar(context, block, area, line?.Measure.Percent ?? 0, fill);
                break;
            case BlockKind.Ring:
                var thickness = Math.Max(3, Math.Min(area.Width, area.Height) * 0.08);
                MeterRing.Draw(context, area, line?.Measure.Percent ?? 0, Soft(ink), fill, thickness);
                break;
            case BlockKind.Curve:
                using (context.PushTransform(Matrix.CreateTranslation(area.X, area.Y)))
                {
                    HistoryChart.Draw(
                        context,
                        area.Size,
                        line?.Points ?? [],
                        percent => block.FollowsState ? line?.Thresholds?.LevelOf(percent) ?? AlertLevel.Calm : AlertLevel.Calm,
                        part => part == AlertLevel.Calm ? ink : StateBrush(part),
                        Math.Clamp(area.Height / 24, 1.5, 4));
                }

                break;
            case BlockKind.Icon:
                DrawIcon(context, area, IconKey(block.Icon, state), block.FollowsState && block.Icon == BlockIcon.State ? StateBrush(state) : fill);
                break;
            case BlockKind.Picture:
                DrawPicture(context, block, area);
                break;
            default:
                var radius = block.Shape == BlockShape.Ellipse ? area.Size / 2 : Corner(block, area);
                context.DrawRectangle(fill, null, area, radius.Width, radius.Height);
                break;
        }
    }

    private static string WordsOf(WidgetBlock block, WidgetReading reading) => block.Words switch
    {
        BlockWords.Name => reading.Of(block.Measure)?.Measure.Name ?? "",
        BlockWords.State => reading.Title,
        BlockWords.Program => reading.Greediest,
        _ => block.Text,
    };

    private void DrawLetters(DrawingContext context, WidgetBlock block, Rect area, string text, string widest, AlertLevel level)
    {
        const double iconShare = 1.3;
        var sample = Letters(block, widest, Sample, null);
        if (sample.WidthIncludingTrailingWhitespace <= 0)
        {
            return;
        }

        var needed = sample.WidthIncludingTrailingWhitespace + (block.FollowsState ? Sample * iconShare : 0);
        var size = Sample * Math.Min(area.Height / sample.Height, area.Width / needed);
        var letters = Letters(block, text, size, LettersBrush(block, level));
        var icon = level == AlertLevel.Calm ? 0 : size * iconShare;
        var width = letters.WidthIncludingTrailingWhitespace + icon;
        var x = block.Side switch
        {
            BlockSide.Left => area.X,
            BlockSide.Center => area.X + ((area.Width - width) / 2),
            _ => area.Right - width,
        };
        if (icon > 0)
        {
            DrawIcon(context, new Rect(x, area.Center.Y - (size / 2), size, size), IconKey(BlockIcon.State, level), StateBrush(level));
        }

        context.DrawText(letters, new Point(x + icon, area.Center.Y - (letters.Height / 2)));
    }

    private FormattedText Letters(WidgetBlock block, string text, double size, IBrush? brush)
    {
        var family = block.Font == WidgetStyle.DefaultFont ? Find<FontFamily>("InterFont")! : new FontFamily(block.Font);
        var letters = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(family, weight: block.IsBold ? FontWeight.SemiBold : FontWeight.Normal),
            size,
            brush);
        letters.SetFontFeatures([FontFeature.Parse("tnum")]);
        return letters;
    }

    private IBrush? LettersBrush(WidgetBlock block, AlertLevel level) =>
        level != AlertLevel.Calm && WidgetStyle is { } style && WidgetColors.CanWriteIn(style, block, level, ActualThemeVariant)
            ? StateBrush(level)
            : InkOf(block);

    private static void DrawBar(DrawingContext context, WidgetBlock block, Rect area, double percent, IBrush? fill)
    {
        var share = Math.Clamp(percent, 0, 100) / 100;
        var radius = Corner(block, area);
        context.DrawRectangle(Soft(fill), null, area, radius.Width, radius.Height);
        if (share <= 0)
        {
            return;
        }

        var shown = area.Width >= area.Height
            ? area.WithWidth(area.Width * share)
            : new Rect(area.X, area.Bottom - (area.Height * share), area.Width, area.Height * share);
        using (context.PushClip(new RoundedRect(area, radius.Width)))
        {
            context.DrawRectangle(fill, null, shown, radius.Width, radius.Height);
        }
    }

    private static Size Corner(WidgetBlock block, Rect area)
    {
        var radius = Math.Min(block.Rounding, Math.Min(area.Width, area.Height) / 2);
        return new Size(radius, radius);
    }

    private void DrawPicture(DrawingContext context, WidgetBlock block, Rect area)
    {
        if (block.Picture is not { } bytes || PictureOf(bytes) is not { } picture)
        {
            context.DrawRectangle(Soft(InkOf(block)), null, area, Corner(block, area).Width, Corner(block, area).Height);
            DrawIcon(context, area.Deflate(Math.Min(area.Width, area.Height) / 4), "Icon.Picture", InkOf(block));
            return;
        }

        var scale = Math.Max(area.Width / picture.Size.Width, area.Height / picture.Size.Height);
        var source = new Rect(picture.Size).CenterRect(new Rect(area.Size / scale));
        using (context.PushClip(new RoundedRect(area, Corner(block, area).Width)))
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
        {
            context.DrawImage(picture, source, area);
        }
    }

    private Bitmap? PictureOf(byte[] bytes)
    {
        if (!_pictures.TryGetValue(bytes, out var picture))
        {
            picture = WidgetPicture.Read(bytes);
            _pictures[bytes] = picture;
        }

        return picture;
    }

    private void DrawIcon(DrawingContext context, Rect area, string key, IBrush? brush)
    {
        if (Find<Geometry>(key) is { } drawing)
        {
            LineIcon.Draw(context, area.Deflate(Math.Min(area.Width, area.Height) / 24), drawing, brush, 1.75);
        }
    }

    public static string IconKey(BlockIcon icon, AlertLevel level) => icon == BlockIcon.State ? $"Icon.{level}" : $"Icon.{icon}";

    private IBrush? InkOf(WidgetBlock block) => block.Color is { } color
        ? new SolidColorBrush(Color.Parse(color))
        : Find<IBrush>("Ink");

    private IBrush? StateBrush(AlertLevel level) => Find<IBrush>($"State.{level}");

    private static IBrush? Soft(IBrush? brush) => brush is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, Faint) : brush;

    private T? Find<T>(string key)
        where T : class =>
        this.TryFindResource(key, ActualThemeVariant, out var value) ? value as T : null;
}
