using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.App.Controls;

internal sealed class PiecePainter(Control owner)
{
    private const double Faint = 0.24;

    private Dictionary<byte[], Bitmap?> _lastPictures = [];
    private Dictionary<byte[], Bitmap?> _pictures = [];
    private Dictionary<(string Text, double Size, Typeface Face, Color? Ink), FormattedText> _lastTexts = [];
    private Dictionary<(string Text, double Size, Typeface Face, Color? Ink), FormattedText> _texts = [];
    private WidgetStyle _style = WidgetStyle.Default;

    public void Start()
    {
        (_lastTexts, _texts) = (_texts, _lastTexts);
        _texts.Clear();
        (_lastPictures, _pictures) = (_pictures, _lastPictures);
        foreach (var unused in _pictures.Values)
        {
            unused?.Dispose();
        }

        _pictures.Clear();
    }

    public void Draw(DrawingContext context, WidgetStyle style, WidgetPiece piece, Mark mark)
    {
        _style = style;
        var area = mark.Area;
        switch (mark)
        {
            case LettersMark letters when PieceLayer.GetIsSketch(owner):
                DrawSketch(context, letters, Brush(piece, letters.Tone, letters.Level));
                break;
            case LettersMark letters:
                var ink = Brush(piece, letters.Tone, letters.Level);
                var text = TextOf(letters, ink);
                if (letters.Tone != Tone.OnDrawing && Around(ink) is { } outline && text.BuildGeometry(area.TopLeft) is { } shape)
                {
                    context.DrawGeometry(null, new Pen(outline, 2 * Halo.Width, lineJoin: PenLineJoin.Round), shape);
                }

                context.DrawText(text, area.TopLeft);
                break;
            case IconMark icon when Find<Geometry>(icon.Key) is { } drawing:
                var line = Brush(piece, icon.Tone, icon.Tone == Tone.Letters ? null : icon.Level);
                LineIcon.Draw(context, area.Deflate(area.Width / 24), drawing, line, icon.Thickness, Around(line));
                break;
            case BarMark bar:
                DrawBar(context, bar, Fill(piece, bar.Level));
                break;
            case RingMark { IsHalf: false } ring:
                var color = Fill(piece, ring.Level);
                MeterRing.Draw(context, area, 100 * ring.Share, TrackOf(color), color, ring.Thickness, Around(color));
                break;
            case RingMark half:
                DrawHalf(context, half, Fill(piece, half.Level));
                break;
            case BlocksMark blocks:
                DrawBlocks(context, blocks, Fill(piece, blocks.Level));
                break;
            case CurveMark curve:
                DrawCurve(context, piece, curve);
                break;
            case MirrorMark mirror:
                DrawMirror(context, mirror, Fill(piece, AlertLevel.Calm));
                break;
            case DialMark dial:
                DrawDial(context, dial, Fill(piece, AlertLevel.Calm));
                break;
            case SheetMark sheet:
                var paper = Fill(piece, AlertLevel.Calm);
                DrawAround(context, area, 8, paper);
                using (context.PushClip(new RoundedRect(area, 8)))
                {
                    context.FillRectangle(Soft(paper, 0.12)!, area);
                    context.FillRectangle(paper!, area.WithHeight(sheet.BandHeight));
                }

                break;
            case PlainMark plain:
                var brushOfPlain = Fill(piece, AlertLevel.Calm);
                DrawAround(context, area, plain.Rounding, brushOfPlain);
                context.DrawRectangle(plain.IsSoft && !(Halo.GetIsShown(owner) && piece.Look == PieceLook.Separator) ? Soft(brushOfPlain) : brushOfPlain, null, area, plain.Rounding, plain.Rounding);
                break;
            case PictureMark picture:
                DrawPicture(context, picture, Fill(piece, AlertLevel.Calm));
                break;
        }
    }

    private FormattedText TextOf(LettersMark letters, IBrush? ink)
    {
        var key = (letters.Text, letters.Size, letters.Face, (ink as ISolidColorBrush)?.Color);
        if (!_texts.TryGetValue(key, out var text))
        {
            text = _lastTexts.GetValueOrDefault(key) ?? PieceLayout.Format(letters.Text, letters.Size, letters.Face, ink);
            _texts[key] = text;
        }

        return text;
    }

    private void DrawSketch(DrawingContext context, LettersMark letters, IBrush? ink)
    {
        var height = letters.Area.Height * (letters.IsValue ? 0.62 : 0.4);
        var area = letters.Area.CenterRect(new Rect(0, 0, letters.Area.Width, height));
        context.DrawRectangle(letters.IsValue ? ink : Soft(ink, 0.45), null, area, height / 4, height / 4);
    }

    private void DrawCurve(DrawingContext context, WidgetPiece piece, CurveMark curve)
    {
        var inside = curve.Area.Deflate(curve.Thickness / 2);
        var grid = new Pen(Soft(Ink(piece), 0.16), 1);
        for (var step = 0; step <= curve.Steps && curve.Steps > 0; step++)
        {
            var y = Math.Round(inside.Bottom - (inside.Height * step / curve.Steps)) + 0.5;
            y = Math.Clamp(y, curve.Area.Y + 0.5, curve.Area.Bottom - 0.5);
            context.DrawLine(grid, new Point(inside.X, y), new Point(inside.Right, y));
        }

        using (context.PushTransform(Matrix.CreateTranslation(inside.X, inside.Y)))
        {
            HistoryChart.Draw(
                context,
                inside.Size,
                curve.Points,
                curve.LevelOf,
                level => Fill(piece, level),
                curve.Thickness,
                curve.IsFilled,
                NeedsOutline(Fill(piece, AlertLevel.Calm)));
        }
    }

    private void DrawBar(DrawingContext context, BarMark bar, IBrush? fill)
    {
        var radius = Math.Min(bar.Rounding, Math.Min(bar.Area.Width, bar.Area.Height) / 2);
        DrawAround(context, bar.Area, radius, fill);
        using (context.PushClip(new RoundedRect(bar.Area, radius)))
        {
            context.DrawRectangle(TrackOf(fill), null, bar.Area);
            context.DrawRectangle(fill, null, bar.Area.WithWidth(bar.Area.Width * bar.Share));
        }
    }

    private void DrawHalf(DrawingContext context, RingMark half, IBrush? fill)
    {
        var radius = (half.Area.Width - half.Thickness) / 2;
        var center = new Point(half.Area.Center.X, half.Area.Bottom - (half.Thickness / 2));
        if (Around(fill) is { } around)
        {
            context.DrawGeometry(null, new Pen(around, half.Thickness + (2 * Halo.Width), lineCap: PenLineCap.Round), Arc(1));
        }

        context.DrawGeometry(null, new Pen(TrackOf(fill), half.Thickness, lineCap: PenLineCap.Round), Arc(1));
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

    private void DrawBlocks(DrawingContext context, BlocksMark blocks, IBrush? fill)
    {
        const double gap = 3;
        var width = (blocks.Area.Width - (gap * (BlocksMark.Count - 1))) / BlocksMark.Count;
        var radius = Math.Min(2, blocks.Area.Height / 4);
        for (var index = 0; index < BlocksMark.Count; index++)
        {
            var block = new Rect(blocks.Area.X + (index * (width + gap)), blocks.Area.Y, width, blocks.Area.Height);
            DrawAround(context, block, radius, fill);
            context.DrawRectangle(index < blocks.Lit ? fill : TrackOf(fill), null, block, radius, radius);
        }
    }

    private void DrawMirror(DrawingContext context, MirrorMark mirror, IBrush? fill)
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
            DrawAround(context, new Rect(x, middle - 1 - up, width, up + down + 2), 1, fill);
            context.DrawRectangle(fill, null, new Rect(x, middle - 1 - up, width, up), 1, 1);
            context.DrawRectangle(Soft(fill, 0.45), null, new Rect(x, middle + 1, width, down), 1, 1);
        }

        static double ValueAt(IReadOnlyList<double> points, int count, int index) =>
            points.Count - count + index is var at && at >= 0 && at < points.Count ? Math.Clamp(points[at], 0, 100) / 100 : 0;
    }

    private void DrawDial(DrawingContext context, DialMark dial, IBrush? fill)
    {
        var center = dial.Area.Center;
        var line = Math.Max(1.5, dial.Thickness * 0.5);
        var radius = (dial.Area.Width - line) / 2;
        if (Around(fill) is { } around)
        {
            context.DrawEllipse(around, new Pen(around, line + (2 * Halo.Width)), center, radius, radius);
        }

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
            DrawAround(context, area, rounding, fill);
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
            _pictures[bytes] = picture = _lastPictures.Remove(bytes, out var last) ? last : WidgetPicture.Read(bytes);
        }

        return picture;
    }

    private IBrush? Ink(WidgetPiece piece) => piece.Letters is { } color ? new SolidColorBrush(Color.Parse(color)) : Find<IBrush>("Ink");

    private IBrush? Fill(WidgetPiece piece, AlertLevel level)
    {
        var states = _style.Design!.States;
        var chosen = level != AlertLevel.Calm ? states.Of(level) : (piece is { FollowsState: true, Measure: not null } ? states.Calm : null) ?? piece.Drawing;
        return chosen is not null ? new SolidColorBrush(Color.Parse(chosen))
            : level != AlertLevel.Calm ? Find<IBrush>($"State.{level}")
            : Find<IBrush>("Ink");
    }

    private IBrush? Brush(WidgetPiece piece, Tone tone, AlertLevel? level) => tone switch
    {
        Tone.OnDrawing => Halo.Around(Fill(piece, AlertLevel.Calm)),
        Tone.Drawing => Fill(piece, level ?? AlertLevel.Calm),
        _ => DigitsOf(piece, level) ?? Ink(piece),
    };

    private SolidColorBrush? DigitsOf(WidgetPiece piece, AlertLevel? level) => level switch
    {
        null => null,
        AlertLevel.Calm when !_style.HasNoBackground || piece.Letters is not null => null,
        { } shown => WidgetColors.CanWriteIn(_style, shown, owner.ActualThemeVariant)
            ? new SolidColorBrush(Color.Parse(WidgetColors.StateOf(_style, shown, owner.ActualThemeVariant)))
            : null,
    };

    private IBrush? Around(IBrush? brush) => NeedsOutline(brush) ? Halo.Around(brush) : null;

    private bool NeedsOutline(IBrush? brush) => Halo.GetIsShown(owner) || IsFaint(brush);

    private bool IsFaint(IBrush? brush) =>
        !_style.HasNoBackground && brush is ISolidColorBrush solid && WidgetColors.IsFaint(_style, solid.Color, owner.ActualThemeVariant);

    private IBrush? TrackOf(IBrush? fill) => Soft(fill, IsFaint(fill) ? 1 - Faint : Faint);

    private void DrawAround(DrawingContext context, Rect area, double rounding, IBrush? fill)
    {
        if (Around(fill) is { } around)
        {
            context.DrawRectangle(around, null, area.Inflate(Halo.Width), rounding + Halo.Width, rounding + Halo.Width);
        }
    }

    private static IBrush? Soft(IBrush? brush, double opacity = Faint) =>
        brush is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, opacity) : brush;

    private T? Find<T>(string key)
        where T : class =>
        owner.TryFindResource(key, owner.ActualThemeVariant, out var value) ? value as T : null;
}
