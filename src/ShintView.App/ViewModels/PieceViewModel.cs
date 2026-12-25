using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record IconChoice(PieceIcon? Icon, LiveText Name)
{
    public string Key => Icon is { } icon ? $"Icon.{icon}" : "Icon.Close";

    public override string ToString() => Name.Value;
}

public sealed partial class PieceViewModel : ObservableObject
{
    private static readonly WidgetPiece None = Catalogue.Create(PieceValue.Processor, PieceLook.Number);

    private readonly WorkshopViewModel _workshop;
    private bool _isLoading;
    private (PieceValue Value, WidgetStyle Frame)? _shown;

    public PieceViewModel(WorkshopViewModel workshop)
    {
        _workshop = workshop;
        Letters = new ColorSettingViewModel(WidgetEditorViewModel.TextColors, () => Edit(Piece with { Letters = Letters!.Color }, nameof(Letters)));
        Drawing = new ColorSettingViewModel(Drawings, () => Edit(Piece with { Drawing = Drawing!.Color }, nameof(Drawing)));
    }

    public static IReadOnlyList<ColorChoice> Drawings { get; } =
    [
        new(null, new LiveText("color.auto")),
        new(WidgetColors.Named("Widget.White"), new LiveText("color.white")),
        new(WidgetColors.Named("Widget.Leaf"), new LiveText("color.green")),
        new(WidgetColors.Named("Widget.Sea"), new LiveText("color.sea")),
        new(WidgetColors.Named("Widget.Plum"), new LiveText("color.plum")),
        new(WidgetColors.Named("Widget.Rose"), new LiveText("color.rose")),
        new(WidgetColors.Named("Widget.Clay"), new LiveText("color.orange")),
    ];

    public static IReadOnlyList<IconChoice> AllIcons { get; } =
    [
        new(null, new LiveText("piece.icon.none")),
        new(PieceIcon.Processor, new LiveText("measure.processor.any")),
        new(PieceIcon.Memory, new LiveText("measure.memory.any")),
        new(PieceIcon.Graphics, new LiveText("measure.graphics.any")),
        new(PieceIcon.Disk, new LiveText("measure.disk.any")),
        new(PieceIcon.Network, new LiveText("piece.value.network")),
        new(PieceIcon.Clock, new LiveText("piece.value.clock")),
        new(PieceIcon.Programs, new LiveText("piece.value.program")),
        new(PieceIcon.Star, new LiveText("piece.icon.star")),
        new(PieceIcon.Heart, new LiveText("piece.icon.heart")),
        new(PieceIcon.Bolt, new LiveText("piece.icon.bolt")),
        new(PieceIcon.Game, new LiveText("piece.icon.game")),
        new(PieceIcon.Work, new LiveText("piece.icon.work")),
        new(PieceIcon.Music, new LiveText("piece.icon.music")),
    ];

    public static IReadOnlyList<IconChoice> RealIcons { get; } = [.. AllIcons.Skip(1)];

    public static IReadOnlyList<ValueChoice> Values { get; } = [.. ValueChoice.All.Where(choice => choice.Value != PieceValue.Decoration)];

    public static IReadOnlyList<string> Fonts { get; } = [WidgetStyle.DefaultFont, "Segoe UI", "Arial", "Consolas"];

    [ObservableProperty]
    public partial bool ShowsMore { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CataloguePiece> Looks { get; private set; } = [];

    public ColorSettingViewModel Letters { get; }

    public ColorSettingViewModel Drawing { get; }

    public string Title => WorkshopViewModel.NameOf(Piece);

    public bool HasValue => Piece.Value != PieceValue.Decoration;

    public bool HasLooks => Looks.Count > 1;

    public bool HasName => Has(PieceSettings.Name);

    public bool HasOwnName => Has(PieceSettings.OwnName) && Piece.ShowsName;

    public bool HasPercent => Has(PieceSettings.Percent);

    public bool HasWords => Has(PieceSettings.Words);

    public bool HasLetters => Has(PieceSettings.Letters);

    public bool HasDrawing => Has(PieceSettings.Drawing);

    public bool HasThickness => Has(PieceSettings.Thickness);

    public bool HasState => Has(PieceSettings.State);

    public bool HasPicture => Has(PieceSettings.Picture);

    public bool IsIcon => Piece.Look == PieceLook.Icon;

    public bool HasIcon => Has(PieceSettings.Icon) && !IsIcon;

    public bool HasHeight => Catalogue.RowsOf(Piece) is var rows && rows.Minimum < rows.Maximum;

    public bool HasMore => HasLetters || HasThickness || HasIcon || HasState || HasHeight;

    public ValueChoice? Value
    {
        get => Values.FirstOrDefault(choice => choice.Value == Piece.Value);
        set
        {
            if (value is not null)
            {
                Edit(Piece.With(value.Value));
            }
        }
    }

    public CataloguePiece? Look
    {
        get => Looks.FirstOrDefault(look => look.Piece.Look == Piece.Look);
        set
        {
            if (value is not null && value.Piece.Look != Piece.Look)
            {
                Edit(Piece.With(value.Piece.Look));
            }
        }
    }

    public bool ShowsName
    {
        get => Piece.ShowsName;
        set => Edit(Piece with { ShowsName = value });
    }

    public bool ShowsPercent
    {
        get => Piece.ShowsPercent;
        set => Edit(Piece with { ShowsPercent = value });
    }

    public string Text
    {
        get => Piece.Text;
        set => Edit(Piece with { Text = Clean(value, Piece.LongestWords) }, nameof(Text));
    }

    public string UsualText => HasWords
        ? Texts.Current[Piece.Look == PieceLook.Title ? "piece.title.example" : "piece.text.example"]
        : Texts.Current[Piece.Value == PieceValue.Network ? "piece.value.network" : $"{MeasureViewModel.NameKey(Piece.Measure ?? default)}.any"];

    public IconChoice? Icon
    {
        get => (IsIcon ? RealIcons : AllIcons).FirstOrDefault(choice => choice.Icon == Piece.Icon);
        set
        {
            if (value is not null)
            {
                Edit(Piece with { Icon = value.Icon });
            }
        }
    }

    public string? Font
    {
        get => Piece.Font;
        set => Edit(Piece with { Font = value ?? Piece.Font });
    }

    public bool IsBold
    {
        get => Piece.IsBold;
        set => Edit(Piece with { IsBold = value });
    }

    public int ThicknessIndex
    {
        get => (int)Piece.Thickness;
        set
        {
            if (value >= 0)
            {
                Edit(Piece with { Thickness = (PieceThickness)value });
            }
        }
    }

    public bool FollowsState
    {
        get => Piece.FollowsState;
        set => Edit(Piece with { FollowsState = value });
    }

    public string WidthName => Texts.Current[Catalogue.HasFixedShape(Piece.Look) && Piece.Look != PieceLook.Separator ? "widget.size" : "piece.width"];

    public double SmallestWidth => Catalogue.ColumnsOf(Piece).Minimum;

    public double LargestWidth => Catalogue.ColumnsOf(Piece).Maximum;

    public double Width
    {
        get => Piece.Columns;
        set => Edit(Piece with { Columns = (int)Math.Round(value) }, nameof(Width));
    }

    public double SmallestHeight => Catalogue.RowsOf(Piece).Minimum;

    public double LargestHeight => Catalogue.RowsOf(Piece).Maximum;

    public double Height
    {
        get => Piece.Rows;
        set => Edit(Piece with { Rows = (int)Math.Round(value) }, nameof(Height));
    }

    private WidgetPiece Piece => _workshop.Selected ?? None;

    public static string Clean(string text, int longest)
    {
        var clean = new string([.. text.Where(letter => !char.IsControl(letter))]);
        return clean.Length <= longest ? clean : clean[..(char.IsHighSurrogate(clean[longest - 1]) ? longest - 1 : longest)];
    }

    public void Refresh()
    {
        _isLoading = true;
        ShowLooks();
        Letters.Color = Piece.Letters;
        Drawing.Color = Piece.Drawing;
        OnPropertyChanged(new PropertyChangedEventArgs(null));
        _isLoading = false;
    }

    private void ShowLooks()
    {
        var frame = _workshop.Style with { Design = new WidgetDesign { States = _workshop.Design.States } };
        if (_shown is { } shown && shown.Value == Piece.Value && shown.Frame.LooksLike(frame) && Looks.Any(look => look.Piece.Look == Piece.Look))
        {
            return;
        }

        _shown = (Piece.Value, frame);
        Looks =
        [
            .. Catalogue.LooksOf(Piece.Value)
                .Where(look => HasValue || look == Piece.Look || (IsText(look) && IsText(Piece.Look)))
                .Select(look => new CataloguePiece(Catalogue.Create(Piece.Value, look), frame)),
        ];

        static bool IsText(PieceLook look) => look is PieceLook.Title or PieceLook.SmallText;
    }

    private bool Has(PieceSettings setting) => Piece.Settings.HasFlag(setting);

    private void Edit(WidgetPiece changed, string? change = null)
    {
        if (!_isLoading && _workshop.HasSelection)
        {
            _workshop.Edit(changed, change);
        }
    }
}
