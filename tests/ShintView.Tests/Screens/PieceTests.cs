using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using ShintView.App.Controls;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Design;
using ShintView.Core.Measures;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;
using SkiaSharp;

namespace ShintView.Tests.Screens;

public sealed class PieceTests : IDisposable
{
    private const long Gigabyte = 1L << 30;

    private static readonly string[] Languages = ["en", "fr"];
    private static readonly string[] Walls = ["#FFFFFF", "#808080", "#000000"];
    private static readonly double?[] Percents = [0, 50, 100, null];
    private static readonly DateTime[] Times = [new(2026, 9, 30, 22, 58, 0), new(2026, 5, 1, 0, 0, 0), new(2026, 12, 23, 11, 11, 0)];

    private readonly Window _window;

    public PieceTests()
    {
        Holder.Child = Layer;
        _window = new Window { Content = Holder, Width = 800, Height = 600 };
        _window.Show();
    }

    private PieceLayer Layer { get; } = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

    private ThemeVariantScope Holder { get; } = new();

    public static TheoryData<PieceValue, PieceLook, string> Pieces =>
    [
        .. from value in Enum.GetValues<PieceValue>()
           from look in Catalogue.LooksOf(value)
           from language in Languages
           select new TheoryDataRow<PieceValue, PieceLook, string>(value, look, language),
    ];

    [AvaloniaTheory]
    [MemberData(nameof(Pieces))]
    public void EveryPieceFitsInEverySizeAndState(PieceValue value, PieceLook look, string language)
    {
        Texts.Current.Use(language);
        foreach (var piece in Variants(value, look))
        {
            foreach (var sized in Sizes(piece))
            {
                foreach (var percent in Percents)
                {
                    Check(sized, ReadingOf(percent, forced: null));
                }

                foreach (var level in Enum.GetValues<AlertLevel>())
                {
                    Check(sized, ReadingOf(100, level));
                }
            }
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Pieces))]
    public void EveryPieceIsDrawnInsideItsPlaceOnLightAndDark(PieceValue value, PieceLook look, string language)
    {
        Texts.Current.Use(language);
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            foreach (var sized in Sizes(Catalogue.Create(value, look) with { Icon = Catalogue.IconOf(value) }))
            {
                foreach (var percent in Percents)
                {
                    var picture = Draw([sized with { Column = 1, Row = 1 }], ReadingOf(percent, forced: null), theme);
                    var area = PieceLayout.AreaOf(sized with { Column = 1, Row = 1 });
                    Assert.True(picture.HasInk(area), $"{value} {look} {percent} is empty");
                    Assert.True(picture.IsCleanAround(area.Inflate(2)), $"{value} {look} {percent} {sized.Columns}x{sized.Rows} spills out");
                }
            }
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Pieces))]
    public void NoSettingIsUseless(PieceValue value, PieceLook look, string language)
    {
        Texts.Current.Use(language);
        var piece = Catalogue.Create(value, look);
        var atelier = new WorkshopViewModel(new Preferences(new AppSettings()), _ => Task.FromResult(true), () => { });
        atelier.StartEmptyCommand.Execute(null);
        atelier.Add(piece);
        var shown = atelier.Piece;
        var usual = atelier.Selected!;
        var changes = new Dictionary<string, WidgetPiece>();
        Try("name", shown.HasName, usual with { ShowsName = false });
        Try("own name", shown.HasOwnName, usual with { Text = "Zoé" });
        Try("words", shown.HasWords, usual with { Text = "Zoé" });
        Try("percent", shown.HasPercent, usual with { ShowsPercent = false });
        Try("icon", shown.HasIcon || shown.IsIcon, usual with { Icon = PieceIcon.Heart });
        Try("letters", shown.HasLetters, usual with { Letters = "#FF00FF" });
        Try("drawing", shown.HasDrawing, usual with { Drawing = "#FF00FF" });
        Try("thickness", shown.HasThickness, usual with { Thickness = PieceThickness.Thick });
        Try("bold", shown.HasLetters, usual with { IsBold = !usual.IsBold });
        Try("state", shown.HasState, usual with { FollowsState = false });
        Try("width", shown.SmallestWidth < shown.LargestWidth, usual with { Columns = (int)shown.LargestWidth });
        Try("height", shown.HasHeight, usual with { Rows = (int)shown.LargestHeight });

        PieceReading[] readings = [ReadingOf(50, AlertLevel.Calm), ReadingOf(50, AlertLevel.High)];
        Assert.Empty(changes.Where(change => readings.All(reading =>
            Draw([usual], reading, ThemeVariant.Dark).LooksLike(Draw([change.Value.Fit()], reading, ThemeVariant.Dark)))).Select(change => change.Key));

        void Try(string name, bool isShown, WidgetPiece changed)
        {
            if (isShown)
            {
                changes[name] = changed;
            }
        }
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("fr")]
    public void TheWordsOfABarNeverChangeWithItsFillOrItsColor(string language)
    {
        Texts.Current.Use(language);
        PieceLook[] looks = [PieceLook.ThickBar, PieceLook.ThinBar];
        string?[] colors = [.. PieceViewModel.Drawings.Select(choice => choice.Color), "#000000", "#FF00FF"];
        foreach (var look in looks)
        {
            foreach (var sized in Sizes(Catalogue.Create(PieceValue.Memory, look) with { Icon = PieceIcon.Memory }))
            {
                foreach (var percent in new[] { 0.0, 50, 100 })
                {
                    var reading = ReadingOf(percent, AlertLevel.Calm);
                    Rect[] words = [.. PieceLayout.Of(sized, reading).Where(mark => mark is LettersMark or IconMark).Select(mark => mark.Area.Deflate(0.6))];
                    foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
                    {
                        var plain = Draw([sized], reading, theme);
                        Assert.All(words, word => Assert.True(plain.HasInk(word)));
                        Assert.All(colors, color => Assert.True(
                            plain.LooksLike(Draw([sized with { Drawing = color }], reading, theme), words),
                            $"{look} {sized.Columns}x{sized.Rows} at {percent}: {color} is behind the words"));
                    }
                }
            }
        }
    }

    [AvaloniaFact]
    public void TheFilledPartOfABarIsSeenInEveryColor()
    {
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var card = WidgetColors.Named("Card", theme);
            foreach (var color in PieceViewModel.Drawings.Select(choice => choice.Color).Concat([card]))
            {
                var bar = Catalogue.Create(PieceValue.Memory, PieceLook.ThickBar) with { Drawing = color };
                var reading = ReadingOf(50, AlertLevel.Calm);
                var area = PieceLayout.Of(bar, reading).OfType<BarMark>().Single().Area;
                var picture = Draw([bar], reading, theme);
                var filled = picture.Over(card, area.Center - new Vector(20, 0));
                var empty = picture.Over(card, area.Center + new Vector(20, 0));
                Assert.True(Contrast.Ratio(filled, empty) >= 1.5, $"{theme} {color}: {filled} next to {empty}");
            }
        }
    }

    [AvaloniaFact]
    public void ACurveUsesItsHeightWithoutBendingTheValues()
    {
        foreach (var look in new[] { PieceLook.Curve, PieceLook.FilledCurve })
        {
            var piece = Catalogue.Create(PieceValue.Memory, look);
            foreach (var steady in new[] { 0.0, 3, 24, 25, 44, 62, 88, 100 })
            {
                var curve = CurveOf(piece, [.. Enumerable.Repeat(steady, 60)]);
                Assert.Single(curve.Points.Distinct());
                Assert.Equal(steady, curve.Points[0] * curve.Steps * CurveScale.Step / 100, 6);
                Assert.True(steady < CurveScale.Step || curve.Points[0] > 50, $"{steady} uses {curve.Points[0]:0} % of the height");
            }

            double[] moving = [10, 40, 38, 47, 20];
            var drawn = CurveOf(piece, moving);
            Assert.Equal(2, drawn.Steps);
            Assert.Equal(moving, drawn.Points.Select(point => Math.Round(point * drawn.Steps * CurveScale.Step / 100, 6)));
        }

        CurveMark CurveOf(WidgetPiece piece, double[] points)
        {
            var reading = ReadingOf(points[^1], AlertLevel.Calm);
            var percents = reading.Percents.Select(percent => percent with { Points = points });
            return PieceLayout.Of(piece, reading with { Percents = [.. percents] }).OfType<CurveMark>().Single();
        }
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("fr")]
    public void InTheChartsTheNameIsOnTheLeftAndTheFigureOnTheRight(string language)
    {
        Texts.Current.Use(language);
        var charts = new WorkshopViewModel(new Preferences(new AppSettings()), _ => Task.FromResult(true), () => { })
            .Templates.Single(template => template.Style.Design!.Pieces.Any(piece => piece.Look == PieceLook.FilledCurve));
        foreach (var piece in charts.Style.Design!.Pieces)
        {
            var area = PieceLayout.AreaOf(piece);
            var marks = PieceLayout.Of(piece, ReadingOf(50, AlertLevel.Calm));
            var letters = marks.OfType<LettersMark>().ToArray();
            Assert.NotEmpty(letters);
            Assert.All(letters.Where(mark => mark.IsValue && char.IsDigit(mark.Text[0])), mark => Assert.Equal(area.Right, mark.Area.Right, 0.5));
            Assert.All(letters.Where(mark => !mark.IsValue || !char.IsDigit(mark.Text[0])), mark => Assert.True(mark.Area.X < area.Center.X));
            Assert.All(marks.OfType<CurveMark>(), curve => Assert.True(curve.Area.Height >= area.Height * 0.5, $"{piece.Look}: {curve.Area.Height / area.Height:P0}"));
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Pieces))]
    public void WithoutABackgroundEveryPieceKeepsAnOutlineInsideItsPlace(PieceValue value, PieceLook look, string language)
    {
        Texts.Current.Use(language);
        Halo.SetIsShown(Layer, true);
        foreach (var sized in Sizes(Catalogue.Create(value, look)))
        {
            foreach (var percent in Percents)
            {
                PieceReading reading = ReadingOf(percent, forced: null);
                WidgetPiece[] placed = [sized with { Column = 1, Row = 1 }];
                var area = PieceLayout.AreaOf(placed[0]);
                var outlined = Draw(placed, reading, ThemeVariant.Dark, hasNoBackground: true);
                Assert.True(outlined.IsCleanAround(area.Inflate(2)), $"{value} {look} {percent} spills out");
                Assert.True(look == PieceLook.Picture || outlined.HasBoth(area), $"{value} {look} {percent} has no outline");
            }
        }
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("fr")]
    public void FiveHundredRandomWidgetsAllHold(string language)
    {
        Texts.Current.Use(language);
        var random = new Random(2026);
        for (var number = 0; number < 500; number++)
        {
            var style = RandomWidget(random);
            var design = style.Design!;
            Assert.True(design.IsValid, $"widget {number}");
            var reading = ReadingOf(Pick(random, Percents), random.Next(2) == 0 ? null : Pick(random, Enum.GetValues<AlertLevel>()));
            var widget = new Rect(0, 0, design.Width, design.Height);
            var areas = design.Pieces.Select(PieceLayout.AreaOf).ToArray();
            Assert.All(areas, area => Assert.True(widget.Contains(area), $"widget {number}: a piece is outside"));
            for (var index = 0; index < areas.Length; index++)
            {
                Assert.DoesNotContain(areas.Skip(index + 1), other => other.Intersects(areas[index]));
                Check(design.Pieces[index], reading);
            }

            var picture = Draw(design.Pieces, reading, number % 2 == 0 ? ThemeVariant.Light : ThemeVariant.Dark);
            Assert.True(picture.IsCleanBetween(areas), $"widget {number}: a piece spills out");
            Assert.True(style.LooksLike(DesignFile.Read(DesignFile.Write(style))!), $"widget {number} changes once exported");
            Assert.True(design.Tidy().IsValid, $"widget {number} breaks when tidied");
        }
    }

    [AvaloniaFact]
    public void TheWidgetStaysLightForTheMemoryEverySecond()
    {
        const int seconds = 40;
        const int mostKilobytes = 500;
        var design = new WidgetDesign();
        foreach (var look in Enum.GetValues<PieceLook>())
        {
            var value = Enum.GetValues<PieceValue>().First(value => Catalogue.LooksOf(value).Contains(look));
            design = design.Add(Catalogue.Create(value, look)) ?? design;
        }

        PieceReading[] readings = [ReadingOf(50, forced: null), ReadingOf(100, forced: null)];
        Draw(design.Pieces, readings[0], ThemeVariant.Light);
        Draw(design.Pieces, readings[1], ThemeVariant.Light);
        using var bitmap = new RenderTargetBitmap(new PixelSize(800, 800));
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var second = 0; second < seconds; second++)
        {
            Layer.Reading = readings[second % 2];
            bitmap.Render(Layer);
        }

        Assert.InRange((GC.GetAllocatedBytesForCurrentThread() - before) / seconds / 1024, 1, mostKilobytes);
    }

    [AvaloniaFact]
    public void SmallLettersWithoutABackgroundReadAsWellOnEveryColor()
    {
        Texts.Current.Use("fr");
        Halo.SetIsShown(Holder, true);
        var piece = new PieceLayer
        {
            WidgetStyle = new WidgetStyle
            {
                Model = WidgetModel.Created,
                Design = new WidgetDesign { Pieces = [Catalogue.Create(PieceValue.Memory, PieceLook.Number) with { Id = 1 }] },
            },
            Reading = ReadingOf(50, AlertLevel.Calm),
        };
        var text = new HaloText { Text = "Mémoire 50 %", FontSize = 12, Margin = new Thickness(8) };
        var numbers = new OutlinedText { Text = "Mémoire 50 %", Margin = new Thickness(8) };
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var ink = WidgetColors.Named("Ink", theme);
            numbers.Outline = new SolidColorBrush(Color.Parse(WidgetColors.OutlineOf(ink)));
            Holder.RequestedThemeVariant = theme;
            foreach (var letters in (Control[])[piece, text, numbers])
            {
                Holder.Child = letters;
                _window.UpdateLayout();
                using var bitmap = new RenderTargetBitmap(new PixelSize(240, 80));
                bitmap.Render(letters);
                var picture = new Picture(bitmap);
                double[] shares = [.. Walls.Select(wall => picture.ShareReadableAround(ink, wall))];
                Assert.True(shares.Min() > 0.75 && shares.Max() - shares.Min() < 0.04, $"{letters.GetType().Name}, {theme}: {string.Join(", ", shares.Select(share => $"{share:P0}"))}");
            }
        }
    }

    [AvaloniaFact]
    public void PicturesNoLongerShownLeaveTheMemory()
    {
        var piece = Catalogue.Create(PieceValue.Decoration, PieceLook.Picture);
        var tried = TryPictures(piece);
        Draw([piece], ReadingOf(50, null), ThemeVariant.Dark);
        Draw([piece], ReadingOf(50, AlertLevel.Calm), ThemeVariant.Dark);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(tried, picture => Assert.False(picture.IsAlive));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference[] TryPictures(WidgetPiece piece)
    {
        byte[][] pictures = [.. Enumerable.Range(1, 3).Select(ratio => SamplePictures.Photo(100 * ratio, 100, SKEncodedImageFormat.Jpeg))];
        Picture[] drawings = [.. pictures.Select(Show)];
        Assert.False(drawings[0].LooksLike(drawings[1]));
        Assert.True(Show(pictures[0]).LooksLike(drawings[0]));
        Assert.True(Show(pictures[1]).LooksLike(drawings[1]));
        return [.. pictures.Select(picture => new WeakReference(picture))];

        Picture Show(byte[] picture) => Draw([piece with { Picture = picture }], ReadingOf(50, null), ThemeVariant.Dark);
    }

    public void Dispose() => _window.Close();

    private static WidgetStyle RandomWidget(Random random)
    {
        var design = new WidgetDesign();
        for (var count = random.Next(1, 13); count > 0; count--)
        {
            var value = Pick(random, Enum.GetValues<PieceValue>());
            design = design.Add(RandomPiece(random, Catalogue.Create(value, Pick(random, [.. Catalogue.LooksOf(value)])))) ?? design;
        }

        for (var step = random.Next(0, 9); step > 0; step--)
        {
            var piece = Pick(random, [.. design.Pieces]);
            design = random.Next(5) switch
            {
                0 => design.Move(piece, random.Next(-6, 30), random.Next(-6, 40))?.Design,
                1 => design.Replace(RandomPiece(random, piece)),
                2 => design.Replace(piece.With(Pick(random, Enum.GetValues<PieceValue>()))),
                3 => design.Replace(piece.With(Pick(random, [.. Catalogue.LooksOf(piece.Value)]))),
                _ => design.Pieces.Count > 1 ? design.Remove(piece.Id) : null,
            } ?? design;
        }

        return new WidgetStyle { Model = WidgetModel.Created, Design = design };
    }

    private static WidgetPiece RandomPiece(Random random, WidgetPiece piece)
    {
        var settings = Catalogue.SettingsOf(piece.Look);
        string[] texts = ["", "PC", "Mon ordinateur", "WWWWWWWWWWWWWWWWWWWW", "Température élevée", "处理器使用率"];
        return piece with
        {
            Columns = random.Next(0, 32),
            Rows = random.Next(0, 32),
            Text = settings.HasFlag(PieceSettings.OwnName) || settings.HasFlag(PieceSettings.Words) ? Pick(random, texts) : "",
            ShowsName = random.Next(2) == 0,
            ShowsPercent = random.Next(2) == 0,
            Icon = settings.HasFlag(PieceSettings.Icon) && (piece.Look == PieceLook.Icon || random.Next(2) == 0)
                ? Pick(random, Enum.GetValues<PieceIcon>())
                : null,
            IsBold = random.Next(2) == 0,
            Thickness = Pick(random, Enum.GetValues<PieceThickness>()),
            FollowsState = random.Next(2) == 0,
            Drawing = random.Next(2) == 0 ? null : $"#{random.Next(0x1000000):X6}",
        };
    }

    private static T Pick<T>(Random random, T[] choices) => choices[random.Next(choices.Length)];

    private static IEnumerable<WidgetPiece> Variants(PieceValue value, PieceLook look)
    {
        var usual = Catalogue.Create(value, look);
        var settings = Catalogue.SettingsOf(look);
        string[] texts = settings.HasFlag(PieceSettings.Words) ? ["", "Mon PC de salon", new string('W', WidgetPiece.LongestText)]
            : settings.HasFlag(PieceSettings.OwnName) ? ["", "PC", new string('W', WidgetPiece.LongestName)]
            : [""];
        PieceIcon?[] icons = look == PieceLook.Icon ? [PieceIcon.Star] : settings.HasFlag(PieceSettings.Icon) ? [null, PieceIcon.Bolt] : [null];
        bool[] onlyOn = [true];
        bool[] both = [true, false];
        return from text in texts
               from icon in icons
               from showsName in settings.HasFlag(PieceSettings.Name) ? both : onlyOn
               from showsPercent in settings.HasFlag(PieceSettings.Percent) ? both : onlyOn
               from followsState in settings.HasFlag(PieceSettings.State) ? both : onlyOn
               from thickness in settings.HasFlag(PieceSettings.Thickness)
                   ? Enum.GetValues<PieceThickness>()
                   : [usual.Thickness]
               select (usual with
               {
                   Text = text,
                   Icon = icon,
                   ShowsName = showsName,
                   ShowsPercent = showsPercent,
                   FollowsState = followsState,
                   Thickness = thickness,
               }).Fit();
    }

    private static IEnumerable<WidgetPiece> Sizes(WidgetPiece piece) =>
        from columns in new[] { 0, piece.Columns, 99 }
        from rows in new[] { 0, piece.Rows, 99 }
        select (piece with { Columns = columns, Rows = rows }).Fit();

    private static void Check(WidgetPiece piece, PieceReading reading)
    {
        const double slack = 0.6;
        var where = $"{piece.Value} {piece.Look} {piece.Columns}x{piece.Rows} \"{piece.Text}\" name={piece.ShowsName} percent={piece.ShowsPercent} "
            + $"icon={piece.Icon} state={piece.FollowsState} {piece.Thickness}";
        var area = PieceLayout.AreaOf(piece).Inflate(slack);
        var marks = PieceLayout.Of(piece, reading);
        Assert.NotEmpty(marks);
        foreach (var mark in marks)
        {
            Assert.True(area.Contains(mark.Area), $"{where}: {mark} leaves {area}");
            if (mark is LettersMark letters)
            {
                Assert.True(letters.Size >= Catalogue.SmallestLetters - 0.01, $"{where}: \"{letters.Text}\" is written in {letters.Size:0.0}");
                Assert.True(
                    piece.Value == PieceValue.Program || !letters.Text.Contains('…', StringComparison.Ordinal), $"{where}: \"{letters.Text}\" is cut");
            }

            if (mark is IconMark icon)
            {
                Assert.True(icon.Area.Width >= 10, $"{where}: an icon is only {icon.Area.Width:0.0} wide");
            }
        }

        Mark[] words = [.. marks.Where(mark => mark is LettersMark or IconMark)];
        Mark[] drawings = [.. marks.Where(mark => mark is CurveMark or MirrorMark or BlocksMark or BarMark)];
        for (var index = 0; index < words.Length; index++)
        {
            var covered = words.Skip(index + 1).Concat(drawings)
                .FirstOrDefault(other => other.Area.Deflate(slack).Intersects(words[index].Area.Deflate(slack)));
            Assert.True(covered is null, $"{where}: {words[index]} covers {covered}");
        }

        if (piece.Measure is { } measure && piece.FollowsState && reading.Of(measure).Level is var level and not AlertLevel.Calm)
        {
            Assert.True(words.Any(mark => mark is IconMark { Level: var shown } && shown == level), $"{where}: the state has no icon");
        }
    }

    private static PieceReading ReadingOf(double? percent, AlertLevel? forced)
    {
        const double megabyte = 1 << 20;
        double[] points = percent is { } value ? [.. Enumerable.Range(0, 60).Select(second => value * (0.6 + (0.4 * second / 59)))] : [];
        double? speed = percent is { } share ? share * 88.88 * megabyte : null;
        return new PieceReading(
            [.. Enum.GetValues<Measure>().Select(measure =>
            {
                var key = MeasureViewModel.NameKey(measure);
                return new PercentReading(
                    Texts.Current.Format(key, ("disk", "C:")),
                    Texts.Current.Format($"{key}.short", ("disk", "C:")),
                    percent,
                    percent is { } used ? forced ?? LevelLimits.Usual.LevelOf(used) : AlertLevel.Calm,
                    points,
                    LevelLimits.Usual.LevelOf);
            })],
            new SpeedReading(speed, speed, points, points),
            Times[percent is null ? 0 : (int)percent.Value / 50 % Times.Length],
            percent is { } busy
                ? new ProgramUsage("x", "Microsoft Visual Studio Code Insiders", ProgramLock.None, [new ProcessUsage("code", busy, (long)(63.9 * Gigabyte), 0)])
                : null);
    }

    private Picture Draw(IReadOnlyList<WidgetPiece> pieces, PieceReading reading, ThemeVariant theme, bool hasNoBackground = false)
    {
        Layer.WidgetStyle = new WidgetStyle
        {
            Model = WidgetModel.Created,
            HasNoBackground = hasNoBackground,
            Design = new WidgetDesign { Pieces = [.. pieces.Select((piece, index) => piece with { Id = index + 1 })] },
        };
        Layer.Reading = reading;
        Holder.RequestedThemeVariant = theme;
        var size = new Size(Layer.WidgetStyle.Design!.Width + 32, Layer.WidgetStyle.Design.Height + 32);
        Holder.Measure(size);
        Holder.Arrange(new Rect(size));
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height));
        bitmap.Render(Layer);
        return new Picture(bitmap);
    }

    private sealed class Picture
    {
        private readonly byte[] _pixels;
        private readonly int _width;
        private readonly int _height;

        public Picture(Bitmap bitmap)
        {
            (_width, _height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
            _pixels = new byte[_width * _height * 4];
            var memory = Marshal.AllocHGlobal(_pixels.Length);
            bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), memory, _pixels.Length, _width * 4);
            Marshal.Copy(memory, _pixels, 0, _pixels.Length);
            Marshal.FreeHGlobal(memory);
        }

        public bool HasInk(Rect area) => Points().Any(point => area.Contains(point) && IsInked(point));

        public bool IsCleanAround(Rect area) => IsCleanBetween([area]);

        public bool IsCleanBetween(IReadOnlyList<Rect> areas) =>
            Points().Where(IsInked).All(point => areas.Any(area => area.Inflate(2).Contains(point)));

        public bool LooksLike(Picture other) => _width == other._width && _height == other._height && _pixels.AsSpan().SequenceEqual(other._pixels);

        public bool LooksLike(Picture other, IReadOnlyList<Rect> areas) => _width == other._width && Points()
            .Where(point => areas.Any(area => area.Contains(point)))
            .All(point => _pixels.AsSpan(IndexOf(point), 4).SequenceEqual(other._pixels.AsSpan(IndexOf(point), 4)));

        public bool HasBoth(Rect area)
        {
            var solid = Points().Where(point => area.Inflate(2).Contains(point)).Select(IndexOf).Where(index => _pixels[index + 3] > 200).ToArray();
            return solid.Any(index => _pixels[index + 1] < 60) && solid.Any(index => _pixels[index + 1] > 100);
        }

        public double ShareReadableAround(string ink, string wall)
        {
            var letters = Points().Where(point => _pixels[IndexOf(point) + 3] > 200 && Contrast.Ratio(Over(wall, point), ink) < 1.5).ToArray();
            Assert.NotEmpty(letters);
            var around = Points().Except(letters).Where(point => letters.Any(letter => Point.Distance(letter, point) <= 2)).ToArray();
            return (double)around.Count(point => Contrast.Ratio(Over(wall, point), ink) >= 3) / around.Length;
        }

        public string Over(string card, Point point)
        {
            var behind = Color.Parse(card);
            var pixel = _pixels.AsSpan(IndexOf(point), 4);
            var through = 255 - pixel[3];
            return $"#{pixel[2] + (behind.R * through / 255):X2}{pixel[1] + (behind.G * through / 255):X2}{pixel[0] + (behind.B * through / 255):X2}";
        }

        private int IndexOf(Point point) => (((int)point.Y * _width) + (int)point.X) * 4;

        private IEnumerable<Point> Points() =>
            from y in Enumerable.Range(0, _height)
            from x in Enumerable.Range(0, _width)
            select new Point(x + 0.5, y + 0.5);

        private bool IsInked(Point point) => _pixels[IndexOf(point) + 3] > 24;
    }
}
