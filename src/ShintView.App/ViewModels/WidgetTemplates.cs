using ShintView.App.Theme;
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
    private static readonly PieceValue[] Percents = [PieceValue.Processor, PieceValue.Memory, PieceValue.Graphics, PieceValue.Disk];

    public static WidgetStyle Blank { get; } = Create();

    public static IReadOnlyList<WidgetTemplate> All() =>
    [
        new("template.minimal", "template.minimal.help", Minimal()),
        new("template.numbers", "template.numbers.help", Numbers()),
        new("template.game", "template.game.help", Game()),
        new("template.work", "template.work.help", Work()),
        new("template.charts", "template.charts.help", Charts()),
        new("template.rings", "template.rings.help", Rings()),
        new("template.everything", "template.everything.help", Everything()),
        new("template.disk", "template.disk.help", Disk()),
    ];

    private static WidgetStyle Minimal() => Create(
        Piece(PieceValue.Processor, PieceLook.ThinBar, 0, 0, 12, 4) with { Thickness = PieceThickness.Thin },
        Piece(PieceValue.Memory, PieceLook.ThinBar, 0, 4, 12, 4) with { Thickness = PieceThickness.Thin });

    private static WidgetStyle Numbers() => Create(
        [.. Percents.Select((value, index) => Piece(value, PieceLook.BigNumber, index % 2 * 8, index / 2 * 8, 8, 8))])
        with { Background = Color("Coal"), Rounding = 12 };

    private static WidgetStyle Game() => Create(
        Piece(PieceValue.Graphics, PieceLook.HalfRing, 0, 0, 9) with { Drawing = Color("Plum"), Thickness = PieceThickness.Thick },
        Piece(PieceValue.Processor, PieceLook.HalfRing, 9, 0, 9) with { Drawing = Color("Plum"), Thickness = PieceThickness.Thick },
        Piece(PieceValue.Memory, PieceLook.ThickBar, 0, 14, 18, 5) with { Drawing = Color("Plum"), Icon = PieceIcon.Memory })
        with { Background = Color("Black"), Rounding = 16 };

    private static WidgetStyle Work() => Create(
        Piece(PieceValue.Clock, PieceLook.TimeAndDate, 0, 0, 14, 9),
        Piece(PieceValue.Decoration, PieceLook.Separator, 0, 9, 14, 2),
        Piece(PieceValue.Program, PieceLook.ProgramCard, 0, 11, 14, 8),
        Piece(PieceValue.Memory, PieceLook.ThinBar, 0, 19, 14, 5))
        with { Background = Color("Sand"), Rounding = 12 };

    private static WidgetStyle Charts() => Create(
        Piece(PieceValue.Processor, PieceLook.Curve, 0, 0, 16, 9) with { Drawing = Color("Sea") },
        Piece(PieceValue.Memory, PieceLook.FilledCurve, 0, 9, 16, 11) with { Drawing = Color("Sea") },
        Piece(PieceValue.Network, PieceLook.SpeedCurve, 0, 20, 16, 10) with { Drawing = Color("Sea") })
        with { Background = Color("Navy") };

    private static WidgetStyle Rings() => Create(
        [.. Percents.Select((value, index) => Piece(value, PieceLook.Ring, index * 6, 0, 6))]);

    private static WidgetStyle Everything() => Create(
        Piece(PieceValue.Processor, PieceLook.ThinBar, 0, 0, 14, 5) with { Icon = PieceIcon.Processor },
        Piece(PieceValue.Memory, PieceLook.ThinBar, 0, 5, 14, 5) with { Icon = PieceIcon.Memory },
        Piece(PieceValue.Graphics, PieceLook.ThinBar, 0, 10, 14, 5) with { Icon = PieceIcon.Graphics },
        Piece(PieceValue.Disk, PieceLook.ThinBar, 0, 15, 14, 5) with { Icon = PieceIcon.Disk },
        Piece(PieceValue.Clock, PieceLook.Time, 15, 0, 12, 7),
        Piece(PieceValue.Network, PieceLook.Speeds, 15, 7, 12, 7),
        Piece(PieceValue.Program, PieceLook.ProgramName, 15, 15, 12, 5));

    private static WidgetStyle Disk() => Create(
        Piece(PieceValue.Disk, PieceLook.BigNumber, 0, 0, 11, 9) with { Icon = PieceIcon.Disk },
        Piece(PieceValue.Disk, PieceLook.Blocks, 0, 9, 11, 4) with { ShowsName = false, ShowsPercent = false })
        with { Background = Color("Pine"), Rounding = 12 };

    private static WidgetPiece Piece(PieceValue value, PieceLook look, int column, int row, int columns, int rows = 0) =>
        Catalogue.Create(value, look) with { Column = column, Row = row, Columns = columns, Rows = rows };

    private static string Color(string name) => WidgetColors.Named($"Widget.{name}");

    private static WidgetStyle Create(params WidgetPiece[] pieces) => new()
    {
        Model = WidgetModel.Created,
        Design = new WidgetDesign { Pieces = [.. pieces.Select((piece, index) => (piece with { Id = index + 1 }).Fit())] },
    };
}
