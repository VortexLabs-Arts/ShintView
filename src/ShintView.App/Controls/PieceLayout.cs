using System.Collections.Concurrent;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.App.Controls;

public sealed class PieceLayout
{
    private const double Sample = 100;
    private const double Space = 6;
    private const string Nothing = "–";

    private static readonly ConcurrentDictionary<(string Font, bool IsBold), Typeface> Faces = [];

    private readonly WidgetPiece _piece;
    private readonly PieceReading _reading;
    private readonly PercentReading? _percent;
    private readonly List<Mark> _marks = [];

    private PieceLayout(WidgetPiece piece, PieceReading reading)
    {
        _piece = piece;
        _reading = reading;
        _percent = piece.Measure is { } measure ? reading.Of(measure) : null;
        Area = AreaOf(piece);
    }

    private Rect Area { get; set; }

    private AlertLevel Level => _piece.FollowsState ? _percent?.Level ?? AlertLevel.Calm : AlertLevel.Calm;

    private double Share => Math.Clamp(_percent?.Percent ?? 0, 0, 100) / 100;

    private bool HasHeader => _piece.ShowsName || _piece.ShowsPercent || _piece.Icon is not null;

    private bool IsFlat => _piece.Look is PieceLook.ThinBar or PieceLook.ThickBar or PieceLook.Curve or PieceLook.FilledCurve or PieceLook.Blocks;

    private static string Unavailable => Texts.Current["measure.unavailable"];

    public static Rect AreaOf(WidgetPiece piece) => new(
        WidgetDesign.Edge + (piece.Column * Catalogue.CellWidth) + (Catalogue.Gap / 2),
        WidgetDesign.Edge + (piece.Row * Catalogue.CellHeight) + (Catalogue.Gap / 2),
        (piece.Columns * Catalogue.CellWidth) - Catalogue.Gap,
        (piece.Rows * Catalogue.CellHeight) - Catalogue.Gap);

    public static IReadOnlyList<Mark> Of(WidgetPiece piece, PieceReading reading)
    {
        var layout = new PieceLayout(piece, reading);
        layout.Arrange();
        return layout._marks;
    }

    public static FormattedText Format(string text, double size, Typeface face, IBrush? brush)
    {
        var letters = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush);
        letters.SetFontFeatures([FontFeature.Parse("tnum")]);
        return letters;
    }

    private void Arrange()
    {
        if (!HasHeader && Level != AlertLevel.Calm && IsFlat)
        {
            var (bare, side) = (Area, Math.Min(16, Area.Height));
            Icon(new Rect(bare.Right - side, bare.Center.Y - (side / 2), side, side), $"Icon.{Level}", Tone.Drawing, Level);
            Area = bare.WithWidth(bare.Width - side - 4);
        }

        switch (_piece.Look)
        {
            case PieceLook.Number:
                Header(Area, 44, Level);
                break;
            case PieceLook.BigNumber:
                BigNumber();
                break;
            case PieceLook.ThinBar:
                ThinBar();
                break;
            case PieceLook.ThickBar:
                _marks.Add(new BarMark(Area, Share, 8, Level));
                Header(Area.Deflate(new Thickness(Catalogue.Gap, 0)), 28, AlertLevel.Calm, Area.X + (Area.Width * Share));
                break;
            case PieceLook.Ring:
                Ring();
                break;
            case PieceLook.HalfRing:
                HalfRing();
                break;
            case PieceLook.Curve:
                Curve();
                break;
            case PieceLook.FilledCurve:
                FilledCurve();
                break;
            case PieceLook.Blocks:
                Blocks();
                break;
            case PieceLook.Speeds:
                var (first, second) = Cut(Area, Area.Height / 2, 0);
                Speed(first, isReceived: true, _piece.ShowsName, 24);
                Speed(second, isReceived: false, _piece.ShowsName, 24);
                break;
            case PieceLook.BigSpeed:
                BigSpeed();
                break;
            case PieceLook.SpeedCurve:
                SpeedCurve();
                break;
            case PieceLook.SpeedBars:
                SpeedBars();
                break;
            case PieceLook.Time:
                Clock(Area);
                break;
            case PieceLook.TimeAndDate:
                TimeAndDate();
                break;
            case PieceLook.Dial:
                _marks.Add(new DialMark(Area, _reading.Time.TimeOfDay, Area.Width * Chosen(0.03, 0.05, 0.08)));
                break;
            case PieceLook.Calendar:
                CalendarSheet();
                break;
            case PieceLook.ProgramName:
                ProgramName(Area, Area.Height);
                break;
            case PieceLook.ProgramCard:
                ProgramCard();
                break;
            case PieceLook.ProgramBar:
                ProgramBar();
                break;
            case PieceLook.Title or PieceLook.SmallText:
                var usual = Texts.Current[_piece.Look == PieceLook.Title ? "piece.title.example" : "piece.text.example"];
                Letters(Area, HorizontalAlignment.Left, 56, _piece.IsBold, [string.IsNullOrWhiteSpace(_piece.Text) ? usual : _piece.Text]);
                break;
            case PieceLook.Icon:
                Icon(Area, $"Icon.{_piece.Icon}", Tone.Drawing, thickness: Chosen(1.25, 1.75, 2.5));
                break;
            case PieceLook.Separator:
                var line = Chosen(1, 2, 4);
                _marks.Add(new PlainMark(new Rect(Area.X, Area.Center.Y - (line / 2), Area.Width, line), line / 2, IsSoft: true));
                break;
            default:
                _marks.Add(new PictureMark(Area, _piece.Picture));
                break;
        }
    }

    private double Chosen(double thin, double medium, double thick) => _piece.Thickness switch
    {
        PieceThickness.Thin => thin,
        PieceThickness.Medium => medium,
        _ => thick,
    };

    private void BigNumber()
    {
        var number = Area;
        if (_piece.ShowsName || _piece.Icon is not null || Level != AlertLevel.Calm)
        {
            var (top, rest) = Cut(Area, Math.Clamp(Area.Height * 0.22, 16, 26), 2);
            NameRow(top, 18, Level);
            number = rest;
        }

        Digits(number, HorizontalAlignment.Left, 120, Level);
    }

    private void ThinBar()
    {
        var line = Chosen(3, 5, 8) * Math.Clamp(Area.Height / 32, 1, 1.6);
        BarUnderHeader(line, header => Header(header, 24, AlertLevel.Calm), HasHeader);
    }

    private void BarUnderHeader(double line, Action<Rect> header, bool hasHeader)
    {
        var gap = Area.Height < 32 ? 2 : 4;
        var top = hasHeader ? Math.Min(30, Area.Height - line - gap) : 0;
        var used = top + (hasHeader ? gap : 0) + line;
        var y = Area.Y + ((Area.Height - used) / 2);
        if (hasHeader)
        {
            header(new Rect(Area.X, y, Area.Width, top));
        }

        _marks.Add(new BarMark(new Rect(Area.X, y + used - line, Area.Width, line), Share, line / 2, Level));
    }

    private void Ring()
    {
        var circle = new Rect(Area.X, Area.Y, Area.Width, Area.Width);
        var thickness = Area.Width * Chosen(0.07, 0.1, 0.15);
        _marks.Add(new RingMark(circle, Share, thickness, IsHalf: false, Level));
        var inside = (Area.Width - (2 * thickness)) * 0.8;
        Inside(circle.CenterRect(new Rect(0, 0, inside, inside * 0.8)));
        NameUnder(circle.Bottom + 2);
    }

    private void HalfRing()
    {
        var thickness = Area.Width * Chosen(0.06, 0.09, 0.13);
        _marks.Add(new RingMark(new Rect(Area.X, Area.Y, Area.Width, (Area.Width / 2) + (thickness / 2)), Share, thickness, IsHalf: true, Level));
        var inside = (Area.Width - (2 * thickness)) * 0.68;
        var bottom = Area.Y + (Area.Width / 2) + 6;
        var top = Area.Y + thickness + (Area.Width * 0.06);
        Inside(new Rect(Area.Center.X - (inside / 2), top, inside, bottom - top));
        NameUnder(Area.Y + (Area.Width / 2) + (thickness / 2) + 1);
    }

    private void Inside(Rect box)
    {
        var icon = Level != AlertLevel.Calm ? $"Icon.{Level}" : _piece.Icon is { } own ? $"Icon.{own}" : null;
        if (!_piece.ShowsPercent)
        {
            if (icon is not null)
            {
                Icon(box, icon, Level == AlertLevel.Calm ? Tone.Letters : Tone.Drawing, Level);
            }

            return;
        }

        var number = box;
        if (icon is not null)
        {
            var (top, rest) = Cut(box, box.Height * 0.36, 1);
            Icon(top, icon, Level == AlertLevel.Calm ? Tone.Letters : Tone.Drawing, Level);
            number = rest;
        }

        Digits(number, HorizontalAlignment.Center, 72, AlertLevel.Calm);
    }

    private void NameUnder(double top)
    {
        if (_piece.ShowsName)
        {
            Letters(new Rect(Area.X, top, Area.Width, Area.Bottom - top), HorizontalAlignment.Center, Math.Clamp(Area.Width * 0.13, 11, 16), isBold: false, Names());
        }
    }

    private void Curve()
    {
        var chart = Area;
        if (HasHeader)
        {
            var (top, rest) = Cut(Area, Math.Clamp(Area.Height * 0.32, 14, 28), 3);
            Header(top, 24, AlertLevel.Calm);
            chart = rest;
        }

        _marks.Add(new CurveMark(chart, _percent!.Points, Chosen(1.25, 2, 3.5), IsFilled: false, LevelOfPoint));
    }

    private void FilledCurve()
    {
        var chart = Area;
        if (HasHeader)
        {
            var (top, rest) = Cut(Area, Math.Clamp(Area.Height * 0.4, 18, 48), 2);
            var name = top;
            if (_piece.ShowsPercent)
            {
                var least = (_piece.ShowsName || _piece.Icon is not null || _piece.FollowsState ? NameWidth() + Space : 0) + (_piece.FollowsState ? 18 : 0);
                var number = Digits(new Rect(top.X, top.Y, top.Width - least, top.Height), HorizontalAlignment.Left, 40, AlertLevel.Calm);
                name = new Rect(number.Right + Space, top.Y, top.Right - number.Right - Space, Math.Min(top.Height, 20));
            }

            NameRow(name, 14, Level, HorizontalAlignment.Right);
            chart = rest;
        }

        _marks.Add(new CurveMark(chart, _percent!.Points, 2, IsFilled: true, LevelOfPoint));
    }

    private AlertLevel LevelOfPoint(double percent) => _piece.FollowsState ? _percent!.LevelOf(percent) : AlertLevel.Calm;

    private void Blocks()
    {
        var blocks = Area;
        if (HasHeader)
        {
            var (top, rest) = Cut(Area, Math.Clamp(Area.Height * 0.52, 14, 28), 2);
            Header(top, 24, AlertLevel.Calm);
            blocks = rest;
        }

        _marks.Add(new BlocksMark(blocks, (int)Math.Ceiling(Share * BlocksMark.Count), Level));
    }

    private void Header(Rect box, double largest, AlertLevel digitsLevel, double? filledUntil = null)
    {
        var name = box;
        if (_piece.ShowsPercent || _piece.Look == PieceLook.Number)
        {
            var least = _piece.ShowsName || _piece.Icon is not null ? NameWidth() + Space : 0;
            var state = _piece.FollowsState ? 18 : 0;
            var room = Math.Min(box.Width - least - state, _piece.ShowsName ? Math.Max(48, box.Width * 0.4) : double.MaxValue);
            var number = Digits(
                new Rect(box.Right - room, box.Y, room, box.Height), HorizontalAlignment.Right, largest, digitsLevel, filledUntil);
            var icon = Math.Min(number.Height, 18);
            if (Level != AlertLevel.Calm)
            {
                var side = Math.Min(icon, number.X - box.X - least - 3);
                Icon(new Rect(number.X - side - 3, box.Center.Y - (side / 2), side, side), $"Icon.{Level}", Tone.Drawing, Level, filledUntil: filledUntil);
            }

            name = new Rect(box.X, box.Y, Math.Max(0, number.X - state - Space - box.X), box.Height);
            NameRow(name, Math.Max(12, number.Height * 0.62), AlertLevel.Calm, filledUntil: filledUntil);
        }
        else
        {
            NameRow(name, 18, Level, filledUntil: filledUntil);
        }
    }

    private void NameRow(
        Rect box, double largest, AlertLevel level, HorizontalAlignment side = HorizontalAlignment.Left, double? filledUntil = null)
    {
        const double smallestIcon = 12;
        if (level != AlertLevel.Calm)
        {
            var state = Math.Clamp(Math.Min(box.Height, largest), smallestIcon, 20);
            var at = side == HorizontalAlignment.Left && !_piece.ShowsName && _piece.Icon is null ? box.X : box.Right - state;
            Icon(new Rect(at, box.Center.Y - (state / 2), state, state), $"Icon.{level}", Tone.Drawing, level, filledUntil: filledUntil);
            box = box.WithWidth(Math.Max(0, box.Width - state - 4));
        }

        if (_piece.Icon is { } icon)
        {
            var free = _piece.ShowsName ? box.Width - 4 - SmallestNameWidth() : box.Width;
            var picture = Math.Clamp(Math.Min(box.Height, largest * 1.15), smallestIcon, Math.Clamp(free, smallestIcon, 22));
            var at = side == HorizontalAlignment.Right && !_piece.ShowsName ? box.Right - picture : box.X;
            if (side == HorizontalAlignment.Right && _piece.ShowsName)
            {
                var names = Letters(new Rect(box.X + picture + 4, box.Y, box.Width - picture - 4, box.Height), side, largest, false, Names());
                at = names.X - picture - 4;
            }

            Icon(new Rect(at, box.Center.Y - (picture / 2), picture, picture), $"Icon.{icon}", ToneFor(filledUntil), filledUntil: filledUntil);
            box = new Rect(box.X + picture + 4, box.Y, Math.Max(0, box.Width - picture - 4), box.Height);
            if (side == HorizontalAlignment.Right)
            {
                return;
            }
        }

        if (_piece.ShowsName)
        {
            Letters(box, side, largest, isBold: false, Names(), filledUntil: filledUntil);
        }
    }

    private static Tone ToneFor(double? filledUntil) => filledUntil is null ? Tone.Letters : Tone.OnDrawing;

    private Rect Digits(Rect box, HorizontalAlignment side, double largest, AlertLevel level, double? filledUntil = null) => _percent?.Percent is { } percent
        ? Letters(box, side, largest, _piece.IsBold, [Texts.Format.Percent(percent)], Texts.Format.Percent(100), level, filledUntil)
        : Missing(box, side, filledUntil);

    private Rect Missing(Rect box, HorizontalAlignment side, double? filledUntil = null) =>
        Letters(box, side, 14, isBold: false, [Unavailable, Unavailable.Replace(' ', '\n'), Nothing], filledUntil: filledUntil);

    private void Speed(Rect box, bool isReceived, bool isNamed, double largest)
    {
        var arrow = Math.Clamp(box.Height * 0.7, 12, 22);
        Icon(new Rect(box.X, box.Center.Y - (arrow / 2), arrow, arrow), isReceived ? "Icon.Received" : "Icon.Sent", Tone.Letters);
        var rest = new Rect(box.X + arrow + 4, box.Y, box.Width - arrow - 4, box.Height);
        if (!isNamed)
        {
            SpeedDigits(rest, HorizontalAlignment.Left, isReceived, largest);
            return;
        }

        string[] labels = [Texts.Current["piece.received"], Texts.Current["piece.sent"]];
        var longest = labels.MaxBy(label => WidthOf(label, Face(isBold: false)))!;
        var least = WidthOf(longest, Face(isBold: false)) * Catalogue.SmallestLetters;
        var value = SpeedDigits(
            new Rect(rest.X + least + Space, rest.Y, rest.Width - least - Space, rest.Height), HorizontalAlignment.Right, isReceived, largest);
        Letters(
            new Rect(rest.X, rest.Y, Math.Max(least, value.X - rest.X - Space), rest.Height),
            HorizontalAlignment.Left,
            Math.Max(12, value.Height * 0.62),
            isBold: false,
            [labels[isReceived ? 0 : 1]],
            longest);
    }

    private Rect SpeedDigits(Rect box, HorizontalAlignment side, bool isReceived, double largest)
    {
        const double fastest = 8888.8 * 1024 * 1024;
        return (isReceived ? _reading.Speed.Received : _reading.Speed.Sent) is { } speed
            ? Letters(box, side, largest, _piece.IsBold, [Texts.Format.Speed(speed)], Texts.Format.Speed(fastest))
            : Missing(box, side);
    }

    private void BigSpeed()
    {
        var number = Area;
        if (_piece.ShowsName || _piece.Icon is not null)
        {
            var (top, rest) = Cut(Area, Math.Clamp(Area.Height * 0.26, 16, 26), 2);
            NameRow(top, 18, AlertLevel.Calm);
            number = rest;
        }

        SpeedDigits(number, HorizontalAlignment.Left, isReceived: true, 80);
    }

    private void SpeedCurve()
    {
        var (top, chart) = Cut(Area, Math.Clamp(Area.Height * 0.28, 16, 26), 4);
        var half = (top.Width - Space) / 2;
        Speed(top.WithWidth(half), isReceived: true, isNamed: false, 18);
        Speed(new Rect(top.X + half + Space, top.Y, half, top.Height), isReceived: false, isNamed: false, 18);
        var highest = Math.Max(1, _reading.Speed.ReceivedPoints.Concat(_reading.Speed.SentPoints).DefaultIfEmpty().Max());
        _marks.Add(new CurveMark(chart, Scaled(_reading.Speed.ReceivedPoints, highest), 2, IsFilled: true, _ => AlertLevel.Calm));
        _marks.Add(new CurveMark(chart, Scaled(_reading.Speed.SentPoints, highest), 1.25, IsFilled: false, _ => AlertLevel.Calm));
    }

    private void SpeedBars()
    {
        const double least = 100;
        var values = Math.Max(least, Area.Width * 0.38);
        var (top, bottom) = Cut(Area.WithWidth(values), Area.Height / 2, 0);
        Speed(top, isReceived: true, isNamed: false, 20);
        Speed(bottom, isReceived: false, isNamed: false, 20);
        _marks.Add(new MirrorMark(
            new Rect(Area.X + values + Space, Area.Y, Area.Width - values - Space, Area.Height),
            Scaled(_reading.Speed.ReceivedPoints, _reading.Speed.ReceivedPoints.DefaultIfEmpty().Max()),
            Scaled(_reading.Speed.SentPoints, _reading.Speed.SentPoints.DefaultIfEmpty().Max())));
    }

    private static double[] Scaled(IReadOnlyList<double> points, double highest) => [.. points.Select(point => 92 * point / Math.Max(1, highest))];

    private void Clock(Rect box)
    {
        var culture = Texts.Current.Culture;
        var widest = new DateTime(2000, 1, 1, 22, 58, 0).ToString("t", culture);
        Letters(box, HorizontalAlignment.Left, 120, _piece.IsBold, [_reading.Time.ToString("t", culture)], widest);
    }

    private void TimeAndDate()
    {
        var date = Math.Clamp(Area.Height * 0.26, 14, 28);
        var (top, bottom) = Cut(Area, Area.Height - date - 2, 2);
        Clock(top);
        Letters(bottom, HorizontalAlignment.Left, 20, isBold: false, [Date("clock.date"), Date("clock.date.short")]);
    }

    private string Date(string format) => _reading.Time.ToString(Texts.Current[format], Texts.Current.Culture);

    private void CalendarSheet()
    {
        var band = Area.Height * 0.28;
        _marks.Add(new SheetMark(Area, band));
        var (top, rest) = Cut(Area.Deflate(new Thickness(4, 0)), band, 0);
        Letters(top, HorizontalAlignment.Center, 24, isBold: true, [Date("MMMM"), Date("MMM")], tone: Tone.OnDrawing);
        var (day, name) = Cut(rest, rest.Height * 0.66, 0);
        Letters(day, HorizontalAlignment.Center, 72, _piece.IsBold, [$"{_reading.Time.Day}"], "28");
        Letters(name.WithHeight(name.Height - 2), HorizontalAlignment.Center, 18, isBold: false, [Date("dddd"), Date("ddd")]);
    }

    private void ProgramName(Rect box, double tile)
    {
        var side = Math.Min(tile, 40);
        var square = new Rect(box.X, box.Center.Y - (side / 2), side, side);
        _marks.Add(new PlainMark(square, side / 4, IsSoft: true));
        var name = _reading.Program?.Name;
        var first = name is { Length: > 0 } ? StringInfo.GetNextTextElement(name).ToUpper(Texts.Current.Culture) : Nothing;
        Letters(square.Deflate(side / 8), HorizontalAlignment.Center, side * 0.6, isBold: true, [first]);
        var rest = new Rect(square.Right + 8, box.Y, box.Width - side - 8, box.Height);
        if (name is null)
        {
            Missing(rest, HorizontalAlignment.Left);
        }
        else
        {
            Trimmed(rest, 24, name);
        }
    }

    private void ProgramCard()
    {
        var unit = Area.Height / 3.6;
        var (caption, rest) = Cut(Area, unit, 0);
        Letters(caption, HorizontalAlignment.Left, 16, isBold: false, [Texts.Current["piece.greediest"], Texts.Current["piece.greediest.short"]]);
        var (name, use) = Cut(rest, unit * 1.6, 0);
        if (_reading.Program is not { } program)
        {
            Missing(name, HorizontalAlignment.Left);
            return;
        }

        Trimmed(name, 32, program.Name);
        var memory = Texts.Format.Size(program.MemoryBytes);
        Letters(use, HorizontalAlignment.Left, 16, isBold: false,
        [
            Texts.Current.Format("piece.use", ("processor", Texts.Format.Percent(program.ProcessorPercent)), ("memory", memory)),
            memory,
        ]);
    }

    private void ProgramBar()
    {
        var line = Chosen(3, 5, 8) * Math.Clamp(Area.Height / 32, 1, 1.6);
        BarUnderHeader(line, Name, hasHeader: true);
        if (_reading.Program is { } used)
        {
            _marks[^1] = (BarMark)_marks[^1] with { Share = Math.Clamp(used.ProcessorPercent, 0, 100) / 100 };
        }

        void Name(Rect box)
        {
            if (_reading.Program is not { } program)
            {
                Missing(box, HorizontalAlignment.Left);
                return;
            }

            if (_piece.ShowsPercent)
            {
                var number = Letters(
                    new Rect(box.Center.X, box.Y, box.Width / 2, box.Height),
                    HorizontalAlignment.Right,
                    20,
                    _piece.IsBold,
                    [Texts.Format.Percent(program.ProcessorPercent)],
                    Texts.Format.Percent(100));
                box = box.WithWidth(number.X - box.X - Space);
            }

            Trimmed(box, 16, program.Name, isBold: false);
        }
    }

    private string[] Names()
    {
        if (!string.IsNullOrWhiteSpace(_piece.Text))
        {
            return [_piece.Text];
        }

        return _percent is { } percent ? [percent.Name, percent.ShortName] : [Texts.Current["piece.value.network"]];
    }

    private double NameWidth()
    {
        var icon = _piece.Icon is null ? 0 : 16;
        return icon + (_piece.ShowsName ? SmallestNameWidth() : 0);
    }

    private double SmallestNameWidth() => WidthOf(Names()[^1], Face(isBold: false)) * Catalogue.SmallestLetters;

    private void Icon(
        Rect box, string key, Tone tone, AlertLevel level = AlertLevel.Calm, double thickness = 1.75, double? filledUntil = null)
    {
        var side = Math.Min(box.Width, box.Height);
        _marks.Add(new IconMark(
            box.CenterRect(new Rect(0, 0, side, side)), key, filledUntil is null ? tone : Tone.OnDrawing, level, thickness, filledUntil));
    }

    private Rect Letters(
        Rect box,
        HorizontalAlignment side,
        double largest,
        bool isBold,
        string[] choices,
        string? widest = null,
        AlertLevel level = AlertLevel.Calm,
        double? filledUntil = null,
        Tone? tone = null)
    {
        var face = Face(isBold);
        var height = LineHeightOf(face);
        var (lines, size) = choices.Select(Fitted).FirstOrDefault(fitted => fitted.Size >= Catalogue.SmallestLetters, Fitted(choices[^1]));
        var used = new Rect(box.Center, new Size(0, 0));
        var top = box.Center.Y - (lines.Length * height * size / 2);
        foreach (var line in lines)
        {
            var width = WidthOf(line, face) * size;
            var x = side switch
            {
                HorizontalAlignment.Left => box.X,
                HorizontalAlignment.Center => box.Center.X - (width / 2),
                _ => box.Right - width,
            };
            var area = new Rect(x, top, width, height * size);
            _marks.Add(new LettersMark(area, line, size, face, tone ?? ToneFor(filledUntil), level, filledUntil));
            used = used.Width == 0 ? area : used.Union(area);
            top += height * size;
        }

        var reserved = Math.Max(used.Width, widest is null || lines.Length > 1 ? 0 : WidthOf(widest, face) * size);
        return side == HorizontalAlignment.Right ? new Rect(used.Right - reserved, used.Y, reserved, used.Height) : used.WithWidth(reserved);

        (string[] Lines, double Size) Fitted(string choice)
        {
            var parts = choice.Split('\n');
            var needed = parts.Append(widest ?? "").Max(part => WidthOf(part, face));
            return (parts, Math.Max(1, Math.Min(largest, Math.Min(box.Height / (parts.Length * height), box.Width / Math.Max(0.1, needed)))));
        }
    }

    private void Trimmed(Rect box, double largest, string name, bool? isBold = null)
    {
        var face = Face(isBold ?? _piece.IsBold);
        var size = Math.Max(
            Catalogue.SmallestLetters, Math.Min(Math.Min(largest, box.Height / LineHeightOf(face)), box.Width / Math.Max(0.1, WidthOf(name, face))));
        var elements = new StringInfo(name);
        for (var count = elements.LengthInTextElements; WidthOf(name, face) * size > box.Width && count > 1; count--)
        {
            name = $"{elements.SubstringByTextElements(0, count - 1).TrimEnd()}…";
        }

        Letters(box, HorizontalAlignment.Left, size, isBold ?? _piece.IsBold, [name]);
    }

    private Typeface Face(bool isBold) => Faces.GetOrAdd((_piece.Font, isBold), key => new Typeface(
        key.Font == WidgetStyle.DefaultFont ? (FontFamily)Application.Current!.FindResource("InterFont")! : new FontFamily(key.Font),
        weight: key.IsBold ? FontWeight.SemiBold : FontWeight.Normal));

    private static double WidthOf(string text, Typeface face) =>
        text.Length == 0 ? 0 : Format(text, Sample, face, null).WidthIncludingTrailingWhitespace / Sample;

    private static double LineHeightOf(Typeface face) => Format("0", Sample, face, null).Height / Sample;

    private static (Rect Top, Rect Bottom) Cut(Rect box, double height, double gap) =>
        (box.WithHeight(height), new Rect(box.X, box.Y + height + gap, box.Width, box.Height - height - gap));
}
