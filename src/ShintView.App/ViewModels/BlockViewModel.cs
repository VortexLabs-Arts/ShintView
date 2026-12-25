using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Controls;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record BlockPicture(BlockIcon Icon, LiveText Name)
{
    public string Key => DesignLayer.IconKey(Icon, AlertLevel.Calm);

    public override string ToString() => Name.Value;
}

public sealed partial class BlockViewModel : ObservableObject
{
    private static readonly WidgetBlock None = new() { Area = new BlockArea(0, 0, 12, 12) };

    private readonly WorkshopViewModel _workshop;
    private bool _isLoading;

    public BlockViewModel(WorkshopViewModel workshop)
    {
        _workshop = workshop;
        Color = new ColorSettingViewModel(WidgetEditorViewModel.TextColors, () => Edit(Block with { Color = Color!.Color }, nameof(Color)));
    }

    public static IReadOnlyList<BlockPicture> Icons { get; } =
    [
        new(BlockIcon.State, new LiveText("block.icon.state")),
        new(BlockIcon.Processor, new LiveText("measure.processor.any")),
        new(BlockIcon.Memory, new LiveText("measure.memory.any")),
        new(BlockIcon.Graphics, new LiveText("measure.graphics.any")),
        new(BlockIcon.Disk, new LiveText("measure.disk.any")),
        new(BlockIcon.Star, new LiveText("block.icon.star")),
        new(BlockIcon.Heart, new LiveText("block.icon.heart")),
        new(BlockIcon.Bolt, new LiveText("block.icon.bolt")),
        new(BlockIcon.Game, new LiveText("block.icon.game")),
    ];

    public static IReadOnlyList<string> Fonts { get; } = [WidgetStyle.DefaultFont, "Segoe UI", "Arial", "Consolas"];

    [ObservableProperty]
    public partial bool ShowsMore { get; set; }

    public ColorSettingViewModel Color { get; }

    public string Title => Texts.Current[WorkshopViewModel.NameKey(Block.Kind)];

    public bool HasMeasure => Block.HasMeasure;

    public bool HasLetters => Block.HasLetters;

    public bool HasRounding => Block.HasRounding;

    public bool IsWords => Block.Kind == BlockKind.Words;

    public bool IsOwnText => IsWords && Block.Words == BlockWords.Own;

    public bool IsIcon => Block.Kind == BlockKind.Icon;

    public bool IsPicture => Block.Kind == BlockKind.Picture;

    public bool IsShape => Block.Kind == BlockKind.Shape;

    public bool HasColor => !IsPicture;

    public bool HasPicture => Block.Picture is not null;

    public IReadOnlyList<string> Measures =>
        [.. Enum.GetValues<Measure>().Select(measure => Texts.Current[$"{MeasureViewModel.NameKey(measure)}.any"])];

    public IReadOnlyList<string> WordChoices =>
        [Texts.Current["block.words.own"], Texts.Current["block.words.name"], Texts.Current["block.words.state"], Texts.Current["block.words.program"]];

    public int MeasureIndex
    {
        get => (int)Block.Measure;
        set => Pick(value, Block with { Measure = (Measure)value });
    }

    public int WordsIndex
    {
        get => (int)Block.Words;
        set => Pick(value, Block with { Words = (BlockWords)value });
    }

    public int IconIndex
    {
        get => (int)Block.Icon;
        set => Pick(value, Block with { Icon = (BlockIcon)value });
    }

    public int ShapeIndex
    {
        get => (int)Block.Shape;
        set => Pick(value, Block with { Shape = (BlockShape)value });
    }

    public int SideIndex
    {
        get => (int)Block.Side;
        set => Pick(value, Block with { Side = (BlockSide)value });
    }

    public int WeightIndex
    {
        get => Block.IsBold ? 1 : 0;
        set => Pick(value, Block with { IsBold = value == 1 });
    }

    public string Text
    {
        get => Block.Text;
        set => Edit(Block with { Text = value[..Math.Min(value.Length, WidgetBlock.MaximumTextLength)] }, nameof(Text));
    }

    public bool FollowsState
    {
        get => Block.FollowsState;
        set => Edit(Block with { FollowsState = value });
    }

    public string? Font
    {
        get => Block.Font;
        set => Edit(Block with { Font = value ?? Block.Font });
    }

    public double MinimumSize => Block.Kind == BlockKind.Bar ? 16 : Math.Max(Block.MinimumSide, Block.MinimumSide * Ratio);

    public double MaximumSize => Block.Kind == BlockKind.Bar
        ? _workshop.Design.Width
        : Math.Min(_workshop.Design.Width, _workshop.Design.Height * Ratio);

    public double Size
    {
        get => Block.Area.Width;
        set
        {
            var width = Math.Clamp(Math.Round(value), MinimumSize, Math.Max(MinimumSize, MaximumSize));
            var height = Block.Kind == BlockKind.Bar ? Block.Area.Height : width / Ratio;
            Edit(Block with { Area = Block.Area with { Width = width, Height = height } }, nameof(Size));
        }
    }

    public double Rounding
    {
        get => Block.Rounding;
        set => Edit(Block with { Rounding = Math.Clamp(value, 0, WidgetBlock.MaximumRounding) }, nameof(Rounding));
    }

    public double Transparency
    {
        get => Math.Round((1 - Block.Opacity) * 100);
        set => Edit(Block with { Opacity = Math.Clamp(1 - (value / 100), WidgetBlock.MinimumOpacity, 1) }, nameof(Transparency));
    }

    public string TransparencyText => Texts.Format.Percent(Transparency);

    public string RoundingText => $"{Rounding:0}";

    public string SizeText => $"{Size:0}";

    public decimal? X
    {
        get => (decimal)Math.Round(Block.Area.X);
        set => Place(value, number => Block.Area with { X = number });
    }

    public decimal? Y
    {
        get => (decimal)Math.Round(Block.Area.Y);
        set => Place(value, number => Block.Area with { Y = number });
    }

    public decimal? Width
    {
        get => (decimal)Math.Round(Block.Area.Width);
        set => Place(value, number => Block.Area with { Width = number });
    }

    public decimal? Height
    {
        get => (decimal)Math.Round(Block.Area.Height);
        set => Place(value, number => Block.Area with { Height = number });
    }

    private WidgetBlock Block => _workshop.Selected ?? None;

    private double Ratio => Block.Area.Width / Block.Area.Height;

    public void Refresh()
    {
        _isLoading = true;
        Color.Color = Block.Color;
        OnPropertyChanged(new PropertyChangedEventArgs(null));
        _isLoading = false;
    }

    private void Place(decimal? value, Func<double, BlockArea> change)
    {
        if (value is { } number)
        {
            Edit(Block with { Area = change((double)number) }, "place");
        }
    }

    private void Pick(int index, WidgetBlock changed)
    {
        if (index >= 0)
        {
            Edit(changed);
        }
    }

    private void Edit(WidgetBlock changed, string? change = null)
    {
        if (!_isLoading && _workshop.HasSelection)
        {
            _workshop.Edit(changed, change);
        }
    }
}
