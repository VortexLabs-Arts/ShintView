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

public sealed class PieceLayer : Control
{
    private const double Faint = 0.24;

    public static readonly StyledProperty<WidgetStyle?> WidgetStyleProperty =
        AvaloniaProperty.Register<PieceLayer, WidgetStyle?>(nameof(WidgetStyle));

    public static readonly StyledProperty<PieceReading?> ReadingProperty =
        AvaloniaProperty.Register<PieceLayer, PieceReading?>(nameof(Reading));

    private readonly Dictionary<byte[], Bitmap?> _pictures = [];

    static PieceLayer()
    {
        AffectsRender<PieceLayer>(WidgetStyleProperty, ReadingProperty, TextElement.ForegroundProperty);
        AffectsMeasure<PieceLayer>(WidgetStyleProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<PieceLayer>(false);
    }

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

    public override void Render(DrawingContext context)
    {
        if (WidgetStyle is not { Design: { } design } || Reading is not { } reading)
        {
            return;
        }

        foreach (var piece in design.Pieces)
        {
            foreach (var mark in PieceLayout.Of(piece, reading))
            {
                Draw(context, piece, mark);
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        WidgetStyle?.Design is { } design ? new Size(design.Width, design.Height) : default;

    private void Draw(DrawingContext context, WidgetPiece piece, Mark mark)
    {
        var area = mark.Area;
        switch (mark)
        {
            case LettersMark letters:
                foreach (var (brush, clip) in Tones(piece, letters.Tone, letters.Level, letters.FilledUntil, area))
                {
                    using (context.PushClip(clip))
                    {
                        context.DrawText(PieceLayout.Format(letters.Text, letters.Size, letters.Face, brush), area.TopLeft);
                    }
                }

                break;
            case IconMark icon when Find<Geometry>(icon.Key) is { } drawing:
                foreach (var (brush, clip) in Tones(piece, icon.Tone, icon.Level, icon.FilledUntil, area))
                {
                    using (context.PushClip(clip))
                    {
                        LineIcon.Draw(context, area.Deflate(area.Width / 24), drawing, brush, icon.Thickness);
                    }
                }

                break;
            case BarMark bar:
                DrawBar(context, bar, Fill(piece, bar.Level));
                break;
            case RingMark { IsHalf: false } ring:
                MeterRing.Draw(context, area, 100 * ring.Share, Soft(Fill(piece, ring.Level)), Fill(piece, ring.Level), ring.Thickness);
                break;
            case RingMark half:
                DrawHalf(context, half, Fill(piece, half.Level));
                break;
            case BlocksMark blocks:
                DrawBlocks(context, blocks, Fill(piece, blocks.Level));
                break;
            case CurveMark curve:
                var inside = area.Deflate(curve.Thickness / 2);
                using (context.PushTransform(Matrix.CreateTranslation(inside.X, inside.Y)))
                {
                    HistoryChart.Draw(context, inside.Size, curve.Points, curve.LevelOf, level => Fill(piece, level), curve.Thickness, curve.IsFilled);
                }

                break;
            case MirrorMark mirror:
                DrawMirror(context, mirror, Fill(piece, AlertLevel.Calm));
                break;
            case DialMark dial:
                DrawDial(context, dial, Fill(piece, AlertLevel.Calm));
                break;
            case SheetMark sheet:
                var paper = Fill(piece, AlertLevel.Calm);
                using (context.PushClip(new RoundedRect(area, 8)))
                {
                    context.FillRectangle(Soft(paper, 0.12)!, area);
                    context.FillRectangle(paper!, area.WithHeight(sheet.BandHeight));
                }

                break;
            case PlainMark plain:
                var brushOfPlain = Fill(piece, AlertLevel.Calm);
                context.DrawRectangle(plain.IsSoft ? Soft(brushOfPlain) : brushOfPlain, null, area, plain.Rounding, plain.Rounding);
                break;
            case PictureMark picture:
                DrawPicture(context, picture, Fill(piece, AlertLevel.Calm));
                break;
        }
    }

    private IEnumerable<(IBrush? Brush, Rect Clip)> Tones(WidgetPiece piece, Tone tone, AlertLevel level, double? filledUntil, Rect area)
    {
        var letters = Ink(piece);
        var drawing = Fill(piece, level);
        var over = area.Inflate(1);
        if (filledUntil is { } split)
        {
            var on = OnDrawing(Fill(piece, LevelOf(piece)));
            yield return (on, over.WithWidth(Math.Clamp(split - over.X, 0, over.Width)));
            yield return (letters, new Rect(Math.Clamp(split, over.X, over.Right), over.Y, Math.Clamp(over.Right - split, 0, over.Width), over.Height));
            yield break;
        }

        yield return tone switch
        {
            Tone.OnDrawing => (OnDrawing(drawing), over),
            Tone.Drawing => (drawing, over),
            _ when level != AlertLevel.Calm && WidgetColors.CanWriteIn(WidgetStyle!, level, ActualThemeVariant) => (drawing, over),
            _ => (letters, over),
        };
    }

    private AlertLevel LevelOf(WidgetPiece piece) =>
        piece is { FollowsState: true, Measure: { } measure } ? Reading!.Of(measure).Level : AlertLevel.Calm;

    private static void DrawBar(DrawingContext context, BarMark bar, IBrush? fill)
    {
        var radius = Math.Min(bar.Rounding, Math.Min(bar.Area.Width, bar.Area.Height) / 2);
        using (context.PushClip(new RoundedRect(bar.Area, radius)))
        {
            context.DrawRectangle(Soft(fill), null, bar.Area);
            context.DrawRectangle(fill, null, bar.Area.WithWidth(bar.Area.Width * bar.Share));
        }
    }

    private static void DrawHalf(DrawingContext context, RingMark half, IBrush? fill)
    {
        var radius = (half.Area.Width - half.Thickness) / 2;
        var center = new Point(half.Area.Center.X, half.Area.Bottom - (half.Thickness / 2));
        context.DrawGeometry(null, new Pen(Soft(fill), half.Thickness, lineCap: PenLineCap.Round), Arc(1));
        if (half.Share > 0)
        {
            context.DrawGeometry(null, new Pen(fill, half.Thickness, lineCap: PenLineCap.Round), Arc(half.Share));
        }

        StreamGeometry Arc(double share)
        {
            var angle = Math.PI * (1 - share);
            var arc = new StreamGeometry();
            using var drawing = arc.Open();
            drawing.BeginFigure(center - new Vector(radius, 0), isFilled: false);
            drawing.ArcTo(
                center + new Vector(radius * Math.Cos(angle), -radius * Math.Sin(angle)),
                new Size(radius, radius),
                0,
                isLargeArc: false,
                SweepDirection.Clockwise);
            drawing.EndFigure(isClosed: false);
            return arc;
        }
    }

    private static void DrawBlocks(DrawingContext context, BlocksMark blocks, IBrush? fill)
    {
        const double gap = 3;
        var width = (blocks.Area.Width - (gap * (BlocksMark.Count - 1))) / BlocksMark.Count;
        var radius = Math.Min(2, blocks.Area.Height / 4);
        for (var index = 0; index < BlocksMark.Count; index++)
        {
            var block = new Rect(blocks.Area.X + (index * (width + gap)), blocks.Area.Y, width, blocks.Area.Height);
            context.DrawRectangle(index < blocks.Lit ? fill : Soft(fill), null, block, radius, radius);
        }
    }

    private static void DrawMirror(DrawingContext context, MirrorMark mirror, IBrush? fill)
    {
        const double width = 4;
        const double step = 6;
        var area = mirror.Area;
        var middle = area.Center.Y;
        var count = (int)((area.Width + step - width) / step);
        for (var index = 0; index < count; index++)
        {
            var x = area.Right - width - ((count - 1 - index) * step);
            var up = Math.Max(1.5, ValueAt(mirror.Up, count, index) * ((area.Height / 2) - 1));
            var down = Math.Max(1.5, ValueAt(mirror.Down, count, index) * ((area.Height / 2) - 1));
            context.DrawRectangle(fill, null, new Rect(x, middle - 1 - up, width, up), 1, 1);
            context.DrawRectangle(Soft(fill, 0.45), null, new Rect(x, middle + 1, width, down), 1, 1);
        }

        static double ValueAt(IReadOnlyList<double> points, int count, int index) =>
            points.Count - count + index is var at && at >= 0 && at < points.Count ? Math.Clamp(points[at], 0, 100) / 100 : 0;
    }

    private static void DrawDial(DrawingContext context, DialMark dial, IBrush? fill)
    {
        var center = dial.Area.Center;
        var line = Math.Max(1.5, dial.Thickness * 0.5);
        var radius = (dial.Area.Width - line) / 2;
        context.DrawEllipse(null, new Pen(Soft(fill), line), center, radius, radius);
        for (var hour = 0; hour < 12; hour++)
        {
            var way = Way(hour / 12.0);
            var length = hour % 3 == 0 ? 0.16 : 0.08;
            context.DrawLine(
                new Pen(Soft(fill, 0.6), hour % 3 == 0 ? 2 : 1.25, lineCap: PenLineCap.Round),
                center + (way * radius * 0.86),
                center + (way * radius * (0.86 - length)));
        }

        var hand = new Pen(fill, Math.Max(2, dial.Thickness), lineCap: PenLineCap.Round);
        context.DrawLine(hand, center, center + (Way(dial.Time.TotalHours / 12) * radius * 0.48));
        context.DrawLine(new Pen(fill, Math.Max(1.5, dial.Thickness * 0.6), lineCap: PenLineCap.Round), center, center + (Way(dial.Time.TotalHours) * radius * 0.72));
        context.DrawEllipse(fill, null, center, dial.Thickness, dial.Thickness);

        static Vector Way(double turns) => new(Math.Sin(2 * Math.PI * turns), -Math.Cos(2 * Math.PI * turns));
    }

    private void DrawPicture(DrawingContext context, PictureMark mark, IBrush? fill)
    {
        const double rounding = 8;
        var area = mark.Area;
        if (mark.Picture is not { } bytes || PictureOf(bytes) is not { } picture)
        {
            context.DrawRectangle(Soft(fill), null, area, rounding, rounding);
            if (Find<Geometry>("Icon.Picture") is { } drawing)
            {
                LineIcon.Draw(context, area.Deflate(Math.Min(area.Width, area.Height) / 4), drawing, fill, 1.5);
            }

            return;
        }

        var scale = Math.Max(area.Width / picture.Size.Width, area.Height / picture.Size.Height);
        var source = new Rect(picture.Size).CenterRect(new Rect(area.Size / scale));
        using (context.PushClip(new RoundedRect(area, rounding)))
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

    private IBrush? Ink(WidgetPiece piece) => piece.Letters is { } color ? new SolidColorBrush(Color.Parse(color)) : Find<IBrush>("Ink");

    private IBrush? Fill(WidgetPiece piece, AlertLevel level)
    {
        var states = WidgetStyle!.Design!.States;
        var chosen = level != AlertLevel.Calm ? states.Of(level) : (piece is { FollowsState: true, Measure: not null } ? states.Calm : null) ?? piece.Drawing;
        return chosen is not null ? new SolidColorBrush(Color.Parse(chosen))
            : level != AlertLevel.Calm ? Find<IBrush>($"State.{level}")
            : Find<IBrush>("Ink");
    }

    private static SolidColorBrush? OnDrawing(IBrush? drawing) => drawing is ISolidColorBrush solid
        ? new SolidColorBrush(Color.Parse(WidgetColors.ReadableOn(solid.Color)))
        : null;

    private static IBrush? Soft(IBrush? brush, double opacity = Faint) =>
        brush is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, opacity) : brush;

    private T? Find<T>(string key)
        where T : class =>
        this.TryFindResource(key, ActualThemeVariant, out var value) ? value as T : null;
}
