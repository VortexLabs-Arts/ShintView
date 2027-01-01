using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record PieceRow(int Id, string Icon, string Name)
{
    public override string ToString() => Name;
}

public enum WorkshopPanel
{
    Catalogue,
    Piece,
    Widget,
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
        Style = WidgetTemplates.Blank;
        Preview = new WidgetViewModel(Style, preferences.Thresholds);
        Piece = new PieceViewModel(this);
        Frame = new FrameViewModel(this);
        States = new StatesViewModel(this, preferences);
        Templates = WidgetTemplates.All();
        WidgetExample.Calm.ShowIn(Preview);
        Texts.Current.PropertyChanged += (_, _) => Refresh();
        if (edited is not null)
        {
            _ = StartAsync(edited);
        }
    }

    public IReadOnlyList<WidgetTemplate> Templates { get; }

    public CatalogueViewModel Catalogue { get; } = new();

    public WidgetViewModel Preview { get; }

    public PieceViewModel Piece { get; }

    public FrameViewModel Frame { get; }

    public StatesViewModel States { get; }

    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    [ObservableProperty]
    public partial WidgetStyle Style { get; private set; }

    [ObservableProperty]
    public partial int? SelectedId { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<PieceRow> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial int PanelIndex { get; set; }

    [ObservableProperty]
    public partial int BackdropIndex { get; set; }

    [ObservableProperty]
    public partial bool IsHardToRead { get; private set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = "";

    public WidgetDesign Design => Style.Design!;

    public WidgetPiece? Selected => Design.Find(SelectedId);

    public bool HasSelection => Selected is not null;

    public bool HasPieces => Design.Pieces.Count > 0;

    public bool HasWorkInProgress => _preferences.WorkInProgress is not null;

    public string CountText => Texts.Current.Format(
        "workshop.count", ("count", $"{Design.Pieces.Count}"), ("limit", $"{WidgetDesign.MaximumPieces}"));

    public PieceRow? SelectedRow
    {
        get => Rows.FirstOrDefault(row => row.Id == SelectedId);
        set
        {
            if (value is not null)
            {
                Select(value.Id);
            }
        }
    }

    public static string NameOf(WidgetPiece piece)
    {
        var look = Texts.Current[CataloguePiece.NameKey(piece.Look)];
        return piece.Value == PieceValue.Decoration
            ? piece.Text.Length > 0 ? $"{look} · {piece.Text}" : look
            : $"{ValueChoice.All[(int)piece.Value].Name.Value} · {look}";
    }

    public void Select(int? id)
    {
        if (id != SelectedId)
        {
            _lastChange = null;
            SelectedId = id;
            RefreshSelection();
        }
    }

    public bool Add(WidgetPiece piece)
    {
        if (Design.Add(piece) is { } design)
        {
            Change(design);
            Select(design.Pieces[^1].Id);
            return true;
        }

        Message = Design.IsFull
            ? Texts.Current.Format("workshop.full", ("limit", $"{WidgetDesign.MaximumPieces}"))
            : Texts.Current["workshop.noroom"];
        return false;
    }

    public void Edit(WidgetPiece piece, string? change = null)
    {
        if (Design.Replace(piece) is { } design)
        {
            Change(design, change);
        }
        else
        {
            Message = Texts.Current["workshop.noroom"];
            Piece.Refresh();
        }
    }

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

    public Placement? Drag(WidgetDesign start, WidgetPiece piece, int column, int row)
    {
        var placement = start.Move(piece, column, row);
        if (placement is not null)
        {
            Change(placement.Design, "drag");
        }

        return placement;
    }

    public void Stretch(WidgetDesign start, WidgetPiece piece, int columns, int rows)
    {
        if (start.Replace(piece with { Columns = columns, Rows = rows }) is { } design)
        {
            Change(design, "drag");
        }
    }

    public void EndGesture() => _lastChange = null;

    public void Nudge(int across, int down, bool resizes)
    {
        if (Selected is not { } piece)
        {
            return;
        }

        if (resizes)
        {
            Edit(piece with { Columns = piece.Columns + across, Rows = piece.Rows + down }, "nudge");
        }
        else if (Enumerable.Range(1, WidgetDesign.MaximumRows)
            .Select(step => Design.Move(piece, piece.Column + (across * step), piece.Row + (down * step))?.Design)
            .FirstOrDefault(design => design is not null && !design.LooksLike(Design)) is { } moved)
        {
            Change(moved, "nudge");
        }
    }

    public Task UsePictureAsync(Func<Task<Stream>> open) => TryAsync("workshop.picture.wrong", async () =>
    {
        await using var file = await open();
        if (await WidgetPicture.ImportAsync(file) is not { } picture)
        {
            return false;
        }

        if (Selected is { Look: PieceLook.Picture } piece)
        {
            Edit(piece with { Picture = picture });
        }

        return true;
    });

    public Task ImportAsync(Func<Task<Stream>> open) => TryAsync("workshop.import.wrong", async () =>
    {
        await using var file = await open();
        if (await SmallFile.ReadAsync(file, DesignFile.LargestFile) is not { } bytes
            || await Task.Run(() => DesignFile.Read(bytes) is { } read ? WidgetPicture.Redraw(read) : null) is not { } style)
        {
            return false;
        }

        await StartAsync(style);
        return true;
    });

    public Task ExportAsync(Func<Task<Stream>> open) => TryAsync("workshop.export.wrong", async () =>
    {
        await using var file = await open();
        await file.WriteAsync(DesignFile.Write(Style));
        return true;
    });

    partial void OnPanelIndexChanged(int value)
    {
        if (value != (int)WorkshopPanel.Widget)
        {
            States.IsOpen = false;
        }
    }

    private async Task TryAsync(string problem, Func<Task<bool>> work)
    {
        Message = "";
        try
        {
            if (await work())
            {
                return;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("{0}: {1}", problem, error);
        }

        Message = Texts.Current[problem];
    }

    private void Open(WidgetStyle style)
    {
        _before.Clear();
        _after.Clear();
        SelectedId = null;
        States.IsOpen = false;
        PanelIndex = (int)(style.Design!.Pieces.Count == 0 ? WorkshopPanel.Catalogue : WorkshopPanel.Piece);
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
        Catalogue.ShowOn(Style);
        Rows = [.. Design.Pieces.OrderBy(piece => piece.Row).ThenBy(piece => piece.Column)
            .Select(piece => new PieceRow(piece.Id, ValueChoice.All[(int)piece.Value].Icon, NameOf(piece)))];
        OnPropertyChanged(nameof(Design));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasPieces));
        UseCommand.NotifyCanExecuteChanged();
        TidyCommand.NotifyCanExecuteChanged();
        UseSameColorsCommand.NotifyCanExecuteChanged();
        Frame.Refresh();
        States.Refresh();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedRow));
        Piece.Refresh();
        DuplicateCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void AddPiece(CataloguePiece piece) => Add(piece.Piece);

    [RelayCommand(CanExecute = nameof(HasPieces))]
    private void Tidy() => Change(Design.Tidy());

    [RelayCommand(CanExecute = nameof(HasPieces))]
    private void UseSameColors()
    {
        var (letters, drawing) = (Selected?.Letters, Selected?.Drawing);
        Change(Design with { Pieces = [.. Design.Pieces.Select(piece => piece with { Letters = letters, Drawing = drawing })] });
    }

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

    [RelayCommand(CanExecute = nameof(HasPieces))]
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
    private void Duplicate() => Add(Selected!);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        if (SelectedId is { } id)
        {
            Change(Design.Remove(id));
            Select(null);
        }
    }

    [RelayCommand]
    private void FixColors()
    {
        var unreadable = WidgetColors.HardToRead(Style).Select(piece => piece.Id).ToHashSet();
        var style = Style with
        {
            Design = Design with
            {
                Pieces = [.. Design.Pieces.Select(piece => unreadable.Contains(piece.Id) ? piece with { Letters = null, Drawing = null } : piece)],
            },
        };
        Change(WidgetColors.AreReadable(style) ? style : style with { Background = null, Opacity = 1, Pattern = WidgetPattern.Plain });
    }
}
