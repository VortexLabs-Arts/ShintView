using ShintView.App.Theme;
using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed class WidgetTemplate
{
    public WidgetTemplate(string nameKey, string helpKey, WidgetStyle style)
    {
        Name = new LiveText(nameKey);
        Help = new LiveText(helpKey);
        Style = style;
        Preview = new WidgetViewModel(style, Core.Alerts.MeasureThresholds.Defaults);
        WidgetExample.Calm.ShowIn(Preview);
    }

    public LiveText Name { get; }

    public LiveText Help { get; }

    public WidgetStyle Style { get; }

    public WidgetViewModel Preview { get; }
}

public static class WidgetTemplates
{
    private const double Quiet = 0.75;

    private static readonly Measure[] Measures = Enum.GetValues<Measure>();

    public static WidgetStyle Blank { get; } = Create(240, 160, []);

    public static IReadOnlyList<WidgetTemplate> All() =>
    [
        new("template.dial", "template.dial.help", Dial()),
        new("template.strip", "template.strip.help", Strip()),
        new("template.curves", "template.curves.help", Curves()),
        new("template.big", "template.big.help", Big()),
        new("template.columns", "template.columns.help", Columns()),
        new("template.plain", "template.plain.help", Plain()),
    ];

    public static WidgetBlock NewBlock(BlockKind kind)
    {
        var block = kind switch
        {
            BlockKind.Number => Block(kind, 0, 0, 72, 28) with { IsBold = true },
            BlockKind.Bar => Block(kind, 0, 0, 120, 8) with { Rounding = 4 },
            BlockKind.Ring => Block(kind, 0, 0, 64, 64),
            BlockKind.Curve => Block(kind, 0, 0, 120, 40),
            BlockKind.Words => Block(kind, 0, 0, 120, 20) with { Text = Texts.Current["block.words.example"] },
            BlockKind.Icon => Block(kind, 0, 0, 28, 28),
            BlockKind.Picture => Block(kind, 0, 0, 72, 72) with { Rounding = 8 },
            _ => Block(kind, 0, 0, 120, 64) with { Rounding = 8, Opacity = 0.15 },
        };
        return block with { FollowsState = kind is BlockKind.Bar or BlockKind.Ring or BlockKind.Curve or BlockKind.Icon };
    }

    private static WidgetStyle Dial() => Create(280, 128,
    [
        Block(BlockKind.Ring, 16, 16, 96, 96) with { FollowsState = true },
        Block(BlockKind.Number, 30, 44, 68, 28) with { IsBold = true, Side = BlockSide.Center },
        Name(Measure.Processor, 32, 72, 64, 14) with { Side = BlockSide.Center },
        .. Measures[1..].SelectMany((measure, row) => (WidgetBlock[])
        [
            Name(measure, 136, 17 + (row * 34), 84, 15),
            Block(BlockKind.Number, 220, 16 + (row * 34), 44, 17) with { Measure = measure, IsBold = true, Side = BlockSide.End },
            Block(BlockKind.Bar, 136, 36 + (row * 34), 128, 4) with { Measure = measure, FollowsState = true, Rounding = 2 },
        ]),
    ]);

    private static WidgetStyle Strip() => Create(350, 40,
    [
        .. Measures.SelectMany((measure, column) => (WidgetBlock[])
        [
            Block(BlockKind.Icon, 16 + (column * 84), 10, 20, 20) with { Icon = IconOf(measure), Measure = measure, Opacity = Quiet },
            Block(BlockKind.Number, 42 + (column * 84), 10, 48, 20) with { Measure = measure, IsBold = true, FollowsState = true },
        ]),
    ]) with { Background = WidgetColors.Named("Widget.Coal"), Rounding = WidgetStyle.MaximumRounding };

    private static WidgetStyle Curves() => Create(256, 164,
    [
        .. Measures[..2].SelectMany((measure, row) => (WidgetBlock[])
        [
            Name(measure, 16, 14 + (row * 74), 144, 17),
            Block(BlockKind.Number, 176, 12 + (row * 74), 64, 21) with { Measure = measure, IsBold = true, Side = BlockSide.End },
            Block(BlockKind.Curve, 16, 38 + (row * 74), 224, 36) with { Measure = measure, FollowsState = true },
        ]),
    ]) with { Background = WidgetColors.Named("Widget.Navy") };

    private static WidgetStyle Big() => Create(184, 128,
    [
        Name(Measure.Memory, 16, 14, 152, 17),
        Block(BlockKind.Number, 16, 34, 152, 60) with { Measure = Measure.Memory, IsBold = true },
        Block(BlockKind.Bar, 16, 104, 152, 8) with { Measure = Measure.Memory, FollowsState = true, Rounding = 4 },
    ]) with { Background = WidgetColors.Named("Widget.Sand"), Rounding = 12 };

    private static WidgetStyle Columns() => Create(216, 168,
    [
        .. Measures.SelectMany((measure, column) => (WidgetBlock[])
        [
            Block(BlockKind.Number, 13 + (column * 49), 12, 43, 17) with { Measure = measure, IsBold = true, Side = BlockSide.Center },
            Block(BlockKind.Bar, 22 + (column * 49), 36, 25, 88) with { Measure = measure, FollowsState = true, Rounding = 6 },
            Block(BlockKind.Icon, 24 + (column * 49), 134, 21, 21) with { Icon = IconOf(measure), Measure = measure, Opacity = Quiet },
        ]),
    ]) with { Background = WidgetColors.Named("Widget.Pine"), Rounding = 12 };

    private static WidgetStyle Plain() => Create(304, 96,
    [
        Block(BlockKind.Icon, 16, 16, 36, 36) with { FollowsState = true },
        Block(BlockKind.Words, 64, 14, 224, 22) with { Words = BlockWords.State, IsBold = true },
        Block(BlockKind.Words, 64, 38, 224, 16) with { Words = BlockWords.Program, Opacity = Quiet },
        .. Measures.Select((measure, column) =>
            Block(BlockKind.Bar, 16 + (column * 69), 72, 65, 6) with { Measure = measure, FollowsState = true, Rounding = 3 }),
    ]);

    private static WidgetStyle Create(double width, double height, WidgetBlock[] blocks) => new()
    {
        Model = WidgetModel.Created,
        Design = new WidgetDesign
        {
            Width = width,
            Height = height,
            Blocks = [.. blocks.Select((block, index) => block with { Id = index + 1 })],
        },
    };

    private static WidgetBlock Block(BlockKind kind, double x, double y, double width, double height) =>
        new() { Kind = kind, Area = new BlockArea(x, y, width, height) };

    private static WidgetBlock Name(Measure measure, double x, double y, double width, double height) =>
        Block(BlockKind.Words, x, y, width, height) with { Words = BlockWords.Name, Measure = measure, Opacity = Quiet };

    private static BlockIcon IconOf(Measure measure) => measure switch
    {
        Measure.Processor => BlockIcon.Processor,
        Measure.Memory => BlockIcon.Memory,
        Measure.Graphics => BlockIcon.Graphics,
        _ => BlockIcon.Disk,
    };
}
