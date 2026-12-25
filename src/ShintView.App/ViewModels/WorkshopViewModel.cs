using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record LayerRow(int Id, string Icon, string Name)
{
    public override string ToString() => Name;
}

public sealed record BlockTool(BlockKind Kind, LiveText Name)
{
    public string Icon => IconOf(Kind);

    public static string IconOf(BlockKind kind) => kind switch
    {
        BlockKind.Curve => "Icon.Pulse",
        BlockKind.Icon => "Icon.Star",
        _ => $"Icon.{kind}",
    };

    public override string ToString() => Name.Value;
}

public sealed partial class WorkshopViewModel : ObservableObject
{
    private const int StepsKept = 100;

    private readonly Preferences _preferences;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly Action _close;
    private readonly List<WidgetStyle> _before = [];
    private readonly List<WidgetStyle> _after = [];
    private string? _lastChange;

    public WorkshopViewModel(Preferences preferences, Func<DialogViewModel, Task<bool>> ask, Action close, WidgetStyle? edited = null)
    {
        _preferences = preferences;
        _ask = ask;
        _close = close;
        Tools = [.. Enum.GetValues<BlockKind>().Select(kind => new BlockTool(kind, new LiveText(NameKey(kind))))];
        Style = WidgetTemplates.Blank;
        Preview = new WidgetViewModel(Style, preferences.Thresholds);
        Block = new BlockViewModel(this);
        Frame = new FrameViewModel(this);
        Templates = WidgetTemplates.All();
        WidgetExample.Calm.ShowIn(Preview);
        Texts.Current.PropertyChanged += (_, _) => Refresh();
        if (edited is not null)
        {
            _ = StartAsync(edited);
        }
    }

    public IReadOnlyList<WidgetTemplate> Templates { get; }

    public IReadOnlyList<BlockTool> Tools { get; }

    public WidgetViewModel Preview { get; }

    public BlockViewModel Block { get; }

    public FrameViewModel Frame { get; }

    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    [ObservableProperty]
    public partial WidgetStyle Style { get; private set; }

    [ObservableProperty]
    public partial int? SelectedId { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<LayerRow> Layers { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Guide> Guides { get; private set; } = [];

    [ObservableProperty]
    public partial bool ShowsGrid { get; set; } = true;

    [ObservableProperty]
    public partial int ExampleIndex { get; set; }

    [ObservableProperty]
    public partial int BackdropIndex { get; set; }

    [ObservableProperty]
    public partial bool IsHardToRead { get; private set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = "";

    public WidgetDesign Design => Style.Design!;

    public WidgetBlock? Selected => Design.Find(SelectedId);

    public bool HasSelection => Selected is not null;

    public bool HasBlocks => Design.Blocks.Count > 0;

    public bool HasWorkInProgress => _preferences.WorkInProgress is not null;

    public string CountText => Texts.Current.Format(
        "workshop.count", ("count", $"{Design.Blocks.Count}"), ("limit", $"{WidgetDesign.MaximumBlocks}"));

    public LayerRow? SelectedLayer
    {
        get => Layers.FirstOrDefault(layer => layer.Id == SelectedId);
        set
        {
            if (value is not null)
            {
                Select(value.Id);
            }
        }
    }

    public static string NameKey(BlockKind kind) => kind switch
    {
        BlockKind.Number => "block.number",
        BlockKind.Bar => "block.bar",
        BlockKind.Ring => "block.ring",
        BlockKind.Curve => "block.curve",
        BlockKind.Words => "block.words",
        BlockKind.Icon => "block.icon",
        BlockKind.Picture => "block.picture",
        _ => "block.shape",
    };

    public void Select(int? id)
    {
        if (id != SelectedId)
        {
            _lastChange = null;
            SelectedId = id;
            RefreshSelection();
        }
    }

    public int? Add(BlockKind kind, double? x = null, double? y = null)
    {
        if (Design.IsFull)
        {
            Message = Texts.Current.Format("workshop.full", ("limit", $"{WidgetDesign.MaximumBlocks}"));
            return null;
        }

        var block = WidgetTemplates.NewBlock(kind);
        var area = x is { } left && y is { } top
            ? block.Area with { X = left - (block.Area.Width / 2), Y = top - (block.Area.Height / 2) }
            : Design.FreePlace(Math.Min(block.Area.Width, Design.Width), Math.Min(block.Area.Height, Design.Height));
        return Insert(block with { Area = area });
    }

    public void Edit(WidgetBlock block, string? change = null) => Change(Design.Replace(block), change);

    public void Change(WidgetDesign design, string? change = null) => Change(Style with { Design = design }, change);

    public void Change(WidgetStyle style, string? change = null)
    {
        if (style.LooksLike(Style))
        {
            return;
        }

        var key = change is null ? null : $"{SelectedId} {change}";
        if (key is null || key != _lastChange)
        {
            _before.Add(Style);
            _before.RemoveRange(0, Math.Max(0, _before.Count - StepsKept));
        }

        _lastChange = key;
        _after.Clear();
        Keep(style);
    }

    public void MoveTo(double x, double y, double reach)
    {
        if (Selected is { } block)
        {
            var (design, guides) = Design.Move(block, x, y, SnappingWithin(reach));
            Change(design, "drag");
            Guides = guides;
        }
    }

    public void StretchTo(bool fromLeft, bool fromTop, double x, double y, double reach)
    {
        if (Selected is { } block)
        {
            var (design, guides) = Design.Stretch(block, fromLeft, fromTop, x, y, SnappingWithin(reach));
            Change(design, "drag");
            Guides = guides;
        }
    }

    public void EndGesture()
    {
        _lastChange = null;
        Guides = [];
    }

    public void Nudge(int across, int down, bool resizes)
    {
        if (Selected is not { } block)
        {
            return;
        }

        var step = ShowsGrid ? DesignEditing.GridStep : 1;
        var area = block.Area;
        Edit(
            block with
            {
                Area = resizes
                    ? area with { Width = area.Width + (across * step), Height = area.Height + (down * step) }
                    : area with { X = area.X + (across * step), Y = area.Y + (down * step) },
            },
            "nudge");
    }

    public bool UsePicture(byte[]? picture)
    {
        if (picture is null)
        {
            Message = Texts.Current["workshop.picture.wrong"];
            return false;
        }

        if (Selected is { Kind: BlockKind.Picture } block)
        {
            Edit(block with { Picture = picture });
        }

        return true;
    }

    public string Export() => DesignFile.Write(Style);

    public void Import(string? text)
    {
        if (text is not null && DesignFile.Read(text) is { } style)
        {
            Message = "";
            Open(style);
        }
        else
        {
            Message = Texts.Current["workshop.import.wrong"];
        }
    }

    partial void OnExampleIndexChanged(int value)
    {
        if (value >= 0)
        {
            WidgetExample.All[value].ShowIn(Preview);
        }
    }

    private Snapping SnappingWithin(double reach) => new(reach, ShowsGrid ? DesignEditing.GridStep : 1);

    private int? Insert(WidgetBlock block)
    {
        var known = Design.Blocks.Select(other => other.Id).ToHashSet();
        Change(Design.Add(block));
        Select(Design.Blocks.First(other => !known.Contains(other.Id)).Id);
        return SelectedId;
    }

    private void Open(WidgetStyle style)
    {
        _before.Clear();
        _after.Clear();
        SelectedId = null;
        IsEditing = true;
        Show(style);
    }

    private void Keep(WidgetStyle style)
    {
        _preferences.WorkInProgress = style;
        Show(style);
    }

    private void Show(WidgetStyle style)
    {
        Style = style;
        Refresh();
    }

    private void Refresh()
    {
        Preview.Style = Style with { Scale = 1 };
        Message = "";
        IsHardToRead = !WidgetColors.AreReadable(Style);
        Layers = [.. Design.Blocks.Reverse().Select(block => new LayerRow(block.Id, BlockTool.IconOf(block.Kind), NameOf(block)))];
        OnPropertyChanged(nameof(Design));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasBlocks));
        UseCommand.NotifyCanExecuteChanged();
        Frame.Refresh();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedLayer));
        Block.Refresh();
        DuplicateCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        BringForwardCommand.NotifyCanExecuteChanged();
        SendBackCommand.NotifyCanExecuteChanged();
    }

    private static string NameOf(WidgetBlock block)
    {
        var name = Texts.Current[NameKey(block.Kind)];
        return block switch
        {
            { HasMeasure: true } => $"{name} · {Texts.Current[$"{MeasureViewModel.NameKey(block.Measure)}.any"]}",
            { Kind: BlockKind.Words, Words: BlockWords.Own, Text.Length: > 0 } => $"{name} · {block.Text}",
            _ => name,
        };
    }

    [RelayCommand]
    private void AddBlock(BlockTool tool) => Add(tool.Kind);

    [RelayCommand]
    private async Task ChooseAsync(WidgetTemplate template) => await StartAsync(template.Style);

    [RelayCommand]
    private async Task StartEmptyAsync() => await StartAsync(WidgetTemplates.Blank);

    private async Task StartAsync(WidgetStyle style)
    {
        if (_preferences.WorkInProgress is null || await _ask(new DialogViewModel(
            Texts.Current["workshop.replace.title"],
            Texts.Current["workshop.replace.text"],
            Texts.Current["workshop.replace.confirm"],
            Texts.Current["dialog.cancel"])))
        {
            Open(style);
        }
    }

    [RelayCommand]
    private void Continue() => Open(_preferences.WorkInProgress!);

    [RelayCommand]
    private void Leave() => _close();

    [RelayCommand(CanExecute = nameof(HasBlocks))]
    private void Use()
    {
        _preferences.Widget = Style;
        _preferences.ShowsWidget = true;
        _preferences.WorkInProgress = null;
        _close();
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Travel(_before, _after);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Travel(_after, _before);

    private bool CanUndo() => _before.Count > 0;

    private bool CanRedo() => _after.Count > 0;

    private void Travel(List<WidgetStyle> from, List<WidgetStyle> to)
    {
        to.Add(Style);
        var style = from[^1];
        from.RemoveAt(from.Count - 1);
        _lastChange = null;
        Keep(style);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Duplicate()
    {
        const double shift = 8;
        if (Design.IsFull)
        {
            Message = Texts.Current.Format("workshop.full", ("limit", $"{WidgetDesign.MaximumBlocks}"));
        }
        else if (Selected is { } block)
        {
            Insert(block with { Area = block.Area with { X = block.Area.X + shift, Y = block.Area.Y + shift } });
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        if (SelectedId is { } id)
        {
            Change(Design.Remove(id));
            Select(null);
        }
    }

    [RelayCommand(CanExecute = nameof(CanBringForward))]
    private void BringForward() => Reorder(1);

    [RelayCommand(CanExecute = nameof(CanSendBack))]
    private void SendBack() => Reorder(-1);

    private bool CanBringForward() => HasSelection && Design.Blocks[^1].Id != SelectedId;

    private bool CanSendBack() => HasSelection && Design.Blocks[0].Id != SelectedId;

    private void Reorder(int by) => Change(Design.Reorder(SelectedId!.Value, by));

    [RelayCommand]
    private void FixColors()
    {
        var unreadable = WidgetColors.HardToRead(Style).Select(block => block.Id).ToHashSet();
        var style = Style with
        {
            Design = Design with
            {
                Blocks = [.. Design.Blocks.Select(block => unreadable.Contains(block.Id) ? block with { Color = null, Opacity = 1 } : block)],
            },
        };
        Change(WidgetColors.AreReadable(style) ? style : style with { Background = null, Opacity = 1, Pattern = WidgetPattern.Plain });
        for (var stuck = WidgetColors.HardToRead(Style); stuck.Count > 0 && Design.Blocks[^1].Id != stuck[0].Id; stuck = WidgetColors.HardToRead(Style))
        {
            Change(Design.Reorder(stuck[0].Id, WidgetDesign.MaximumBlocks), "fix");
        }
    }
}
