using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record ValueChoice(PieceValue Value, string Icon, LiveText Name)
{
    public static IReadOnlyList<ValueChoice> All { get; } =
    [
        new(PieceValue.Processor, "Icon.Processor", new LiveText("measure.processor.any")),
        new(PieceValue.Memory, "Icon.Memory", new LiveText("piece.value.memory")),
        new(PieceValue.Graphics, "Icon.Graphics", new LiveText("piece.value.graphics")),
        new(PieceValue.Disk, "Icon.Disk", new LiveText("measure.disk.any")),
        new(PieceValue.Network, "Icon.Network", new LiveText("piece.value.network")),
        new(PieceValue.Clock, "Icon.Clock", new LiveText("piece.value.clock")),
        new(PieceValue.Program, "Icon.Programs", new LiveText("piece.value.program")),
        new(PieceValue.Decoration, "Icon.Shape", new LiveText("piece.value.decoration")),
    ];

    public override string ToString() => Name.Value;
}

public sealed class CataloguePiece
{
    public CataloguePiece(WidgetPiece piece, WidgetStyle frame)
    {
        Piece = piece;
        Name = new LiveText(NameKey(piece.Look));
        Preview = new WidgetViewModel(StyleIn(frame), MeasureThresholds.Defaults);
        WidgetExample.Moving(0).ShowIn(Preview);
    }

    public WidgetPiece Piece { get; }

    public LiveText Name { get; }

    public WidgetViewModel Preview { get; }

    public void ShowOn(WidgetStyle frame) => Preview.Style = StyleIn(frame);

    public override string ToString() => Name.Value;

    public static string NameKey(PieceLook look) => look switch
    {
        PieceLook.Number => "look.number",
        PieceLook.BigNumber => "look.number.big",
        PieceLook.ThinBar => "look.bar.thin",
        PieceLook.ThickBar => "look.bar.thick",
        PieceLook.Ring => "look.ring",
        PieceLook.HalfRing => "look.ring.half",
        PieceLook.Curve => "look.curve",
        PieceLook.FilledCurve => "look.curve.filled",
        PieceLook.Blocks => "look.blocks",
        PieceLook.Speeds => "look.speeds",
        PieceLook.BigSpeed => "look.speed.big",
        PieceLook.SpeedCurve => "look.speed.curve",
        PieceLook.SpeedBars => "look.speed.bars",
        PieceLook.Time => "look.time",
        PieceLook.TimeAndDate => "look.time.date",
        PieceLook.Dial => "look.time.dial",
        PieceLook.Calendar => "look.time.calendar",
        PieceLook.ProgramName => "look.program.name",
        PieceLook.ProgramCard => "look.program.card",
        PieceLook.ProgramBar => "look.program.bar",
        PieceLook.Title => "look.title",
        PieceLook.SmallText => "look.text",
        PieceLook.Icon => "look.icon",
        PieceLook.Separator => "look.separator",
        _ => "look.picture",
    };

    private WidgetStyle StyleIn(WidgetStyle frame) => frame with
    {
        Scale = 1,
        Design = new WidgetDesign { Pieces = [Piece with { Id = 1, Column = 0, Row = 0 }], States = frame.Design!.States },
    };
}

public sealed partial class CatalogueViewModel : ObservableObject
{
    private WidgetStyle _frame = WidgetTemplates.Blank;

    public CatalogueViewModel() => Show();

    [ObservableProperty]
    public partial int ValueIndex { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CataloguePiece> Pieces { get; private set; } = [];

    public void ShowOn(WidgetStyle style)
    {
        var frame = style with { Design = new WidgetDesign { States = style.Design!.States } };
        if (frame.LooksLike(_frame))
        {
            return;
        }

        _frame = frame;
        foreach (var piece in Pieces)
        {
            piece.ShowOn(frame);
        }
    }

    public void Move(double seconds)
    {
        var example = WidgetExample.Moving(seconds);
        foreach (var piece in Pieces)
        {
            example.ShowIn(piece.Preview);
        }
    }

    partial void OnValueIndexChanged(int value) => Show();

    private void Show()
    {
        if (ValueIndex >= 0)
        {
            var value = ValueChoice.All[ValueIndex].Value;
            Pieces = [.. Catalogue.LooksOf(value).Select(look => new CataloguePiece(Catalogue.Create(value, look), _frame))];
        }
    }
}
