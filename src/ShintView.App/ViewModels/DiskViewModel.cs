using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record DriveChoice(DiskDrive Drive, string Name, string Usage, double Percent);

public sealed record DiskRow(int Node, int Depth, string Name, string Size, double Percent, bool IsFolder, bool IsExpanded)
{
    public double Indent => Depth * 16;
}

public sealed record Crumb(int Node, string Name, bool IsLast);

public sealed record FoundRow(FoundItem Item, string Name, string Location, string Size, string Modified, bool CanUninstall, bool IsLocked)
{
    public bool CanRecycle => !CanUninstall && !IsLocked;
}

public sealed record Legend(string BrushKey, LiveText Text);

public sealed record DiskSelection(string Name, string Size, string Facts, string Path, string? Explanation, bool IsLocked);

public sealed partial class DiskViewModel : PageViewModel
{
    private const int ManyScans = 10;
    private const long WorthReading = 1L << 30;

    private readonly IDiskActions _actions;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly HashSet<int> _expanded = [];
    private readonly Queue<DateTime> _recentScans = new();
    private readonly TimeProvider _clock;
    private ScanProgress _progress = new(0, 0);
    private IReadOnlyList<FoundItem> _found = [];
    private CancellationTokenSource? _scan;
    private DiskDrive? _scanned;

    public DiskViewModel(IDiskActions actions, Func<DialogViewModel, Task<bool>> ask, TimeProvider? clock = null)
    {
        _actions = actions;
        _ask = ask;
        _clock = clock ?? TimeProvider.System;
        Drives = DescribeDrives();
        SelectedDrive = Drives.Count == 1 ? Drives[0] : null;
        Filters = DescribeFilters();
        State = PageState.Empty;
        MapDescription = Describe;
        MapSize = node => Tree is { } tree ? Format.Size(tree.Size(node)) : "";
        SmallItems = count => Text.Format("disk.small", ("count", Format.Count(count)));
    }

    public static IReadOnlyList<Legend> Legends { get; } =
    [
        .. Enum.GetValues<FileCategory>().Select(category => new Legend($"Map.{category}", new LiveText(CategoryKey(category)))),
    ];

    [ObservableProperty]
    public partial IReadOnlyList<DriveChoice> Drives { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
    public partial DriveChoice? SelectedDrive { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Choice<DiskFilter>> Filters { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMap), nameof(ShowsList))]
    public partial int FilterIndex { get; set; }

    [ObservableProperty]
    public partial DiskTree? Tree { get; private set; }

    [ObservableProperty]
    public partial int Folder { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial int? Selected { get; set; }

    [ObservableProperty]
    public partial DiskSelection? Selection { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<DiskRow> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial DiskRow? SelectedRow { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Crumb> Crumbs { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FoundRow> Found { get; private set; } = [];

    [ObservableProperty]
    public partial string FoundNote { get; private set; } = "";

    [ObservableProperty]
    public partial bool SuggestsLastResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReadProtected))]
    public partial bool HasReadProtected { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReadProtected))]
    public partial string Unread { get; private set; } = "";

    public bool CanReadProtected => Unread.Length > 0 && !HasReadProtected;

    public Func<int, string> MapDescription { get; }

    public Func<int, string> MapSize { get; }

    public Func<int, string> SmallItems { get; }

    public bool HasSelection => Selected is not null;

    public bool ShowsMap => IsReady && Filter == DiskFilter.Everything;

    public bool ShowsList => IsReady && Filter != DiskFilter.Everything;

    public bool IsFirstScan => Tree is null;

    public string AnalyzeText => Text[Tree is null ? "disk.analyze" : "disk.analyze.again"];

    public double ProgressPercent => _progress.Percent;

    public string ProgressText => Text.Format(
        "disk.progress", ("count", Format.Count(_progress.Files)), ("percent", Format.Percent(_progress.Percent)));

    private DiskFilter Filter => (DiskFilter)Math.Max(0, FilterIndex);

    public static string CategoryKey(FileCategory category) => category switch
    {
        FileCategory.Games => "category.games",
        FileCategory.Videos => "category.videos",
        FileCategory.Images => "category.images",
        FileCategory.Applications => "category.applications",
        FileCategory.Documents => "category.documents",
        FileCategory.Archives => "category.archives",
        FileCategory.System => "category.system",
        _ => "category.other",
    };

    protected override void OnLanguageChanged()
    {
        var drive = SelectedDrive?.Drive;
        var filter = FilterIndex;
        Drives = DescribeDrives();
        SelectedDrive = Drives.FirstOrDefault(choice => choice.Drive == drive);
        Filters = DescribeFilters();
        FilterIndex = filter;
        RefreshRows();
        RefreshSelection();
        RefreshFound();
        RefreshUnread();
        base.OnLanguageChanged();
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(State))
        {
            OnPropertyChanged(nameof(ShowsMap));
            OnPropertyChanged(nameof(ShowsList));
        }
    }

    partial void OnTreeChanged(DiskTree? value)
    {
        OnPropertyChanged(nameof(IsFirstScan));
        OnPropertyChanged(nameof(AnalyzeText));
        _expanded.Clear();
        Selected = null;
        Open(DiskTree.Root);
    }

    partial void OnSelectedChanged(int? value)
    {
        if (value is { } node && Tree is { } tree)
        {
            var isNewlyExpanded = false;
            for (var parent = tree.Parent(node); parent > DiskTree.Root && parent != Folder; parent = tree.Parent(parent))
            {
                isNewlyExpanded |= _expanded.Add(parent);
            }

            if (isNewlyExpanded)
            {
                RefreshRows();
            }
        }

        SelectedRow = Rows.FirstOrDefault(row => row.Node == value);
        RefreshSelection();
    }

    partial void OnSelectedRowChanged(DiskRow? value)
    {
        if (value is not null)
        {
            Selected = value.Node;
        }
    }

    partial void OnFilterIndexChanged(int value) => FindCommand.Execute(null);

    private static string FilterKey(DiskFilter filter) => filter switch
    {
        DiskFilter.Everything => "disk.filter.everything",
        DiskFilter.Largest => "disk.filter.largest",
        DiskFilter.LargeAndOld => "disk.filter.old",
        DiskFilter.Duplicates => "disk.filter.duplicates",
        DiskFilter.Applications => "disk.filter.applications",
        DiskFilter.Downloads => "disk.filter.downloads",
        _ => "disk.filter.grown",
    };

    private static Choice<DiskFilter>[] DescribeFilters() =>
        [.. Enum.GetValues<DiskFilter>().Select(filter => new Choice<DiskFilter>(filter, Text[FilterKey(filter)]))];

    private DriveChoice[] DescribeDrives() =>
    [
        .. _actions.Drives.Select(drive => new DriveChoice(
            drive,
            $"{drive.Label} ({drive.Root[..2]})",
            Text.Format("measure.used", ("used", Format.Size(drive.Used)), ("total", Format.Size(drive.Total))),
            100.0 * drive.Used / drive.Total)),
    ];

    private string Describe(int node)
    {
        if (Tree is not { } tree)
        {
            return "";
        }

        return string.Join(
            Environment.NewLine,
            tree.Name(node),
            $"{Format.Size(tree.Size(node))}, {ShareOf(tree, node)}",
            KindOf(tree, node),
            Text.Format("disk.modified", ("date", Format.Date(tree.Modified(node)))),
            tree.FolderPath(node));
    }

    private static string KindOf(DiskTree tree, int node)
    {
        var category = Text[CategoryKey(tree.Category(node))];
        return tree.IsFolder(node) ? Text.Format("disk.kind.folder", ("category", category)) : category;
    }

    private static string ShareOf(DiskTree tree, int node) => Text.Format(
        "disk.share", ("percent", Format.SmallPercent(Share(tree, node, DiskTree.Root))));

    private static double Share(DiskTree tree, int node, int whole) =>
        tree.Size(whole) > 0 ? 100.0 * tree.Size(node) / tree.Size(whole) : 0;

    private void RefreshRows()
    {
        if (Tree is not { } tree)
        {
            return;
        }

        var selected = Selected;
        var rows = new List<DiskRow>();
        AddRows(tree, Folder, 0, rows);
        Rows = rows;
        Selected = selected;
        SelectedRow = rows.FirstOrDefault(row => row.Node == selected);

        var crumbs = new List<Crumb>();
        for (var node = Folder; ; node = tree.Parent(node))
        {
            crumbs.Insert(0, new Crumb(node, tree.Name(node), IsLast: node == Folder));
            if (node == DiskTree.Root)
            {
                break;
            }
        }

        Crumbs = crumbs;
    }

    private void AddRows(DiskTree tree, int folder, int depth, List<DiskRow> rows)
    {
        foreach (var node in tree.Children(folder))
        {
            var isExpanded = _expanded.Contains(node);
            rows.Add(new DiskRow(
                node,
                depth,
                tree.Name(node),
                Format.Size(tree.Size(node)),
                Share(tree, node, Folder),
                tree.IsFolder(node),
                isExpanded));
            if (isExpanded)
            {
                AddRows(tree, node, depth + 1, rows);
            }
        }
    }

    private void RefreshSelection()
    {
        if (Tree is not { } tree || Selected is not { } node)
        {
            Selection = null;
            return;
        }

        var path = tree.FullPath(node);
        Selection = new DiskSelection(
            tree.Name(node),
            Format.Size(tree.Size(node)),
            string.Join(
                ", ",
                ShareOf(tree, node),
                KindOf(tree, node),
                Text.Format("disk.modified", ("date", Format.Date(tree.Modified(node))))),
            tree.FolderPath(node),
            KnownFolders.TextKeyOf(path) is { } key ? Text[key] : null,
            KnownFolders.IsLocked(path));
    }

    private void RefreshFound()
    {
        Found =
        [
            .. _found.Select(item => new FoundRow(
                item,
                item.Name,
                item.Location,
                Format.Size(item.Size),
                item.Modified is { } date ? Format.Date(date) : "",
                CanUninstall: item.ApplicationId is not null,
                IsLocked: item.ApplicationId is null && KnownFolders.IsLocked($@"{item.Location.TrimEnd('\\')}\{item.Name}"))),
        ];
        FoundNote = Text[$"{FilterKey(Filter)}.note"];
        OnPropertyChanged(nameof(HasFound));
    }

    public bool HasFound => Found.Count > 0;

    private bool CanAnalyze() => SelectedDrive is not null;

    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private Task AnalyzeAsync() => ScanAsync(readsProtected: false);

    [RelayCommand]
    private async Task ReadProtectedAsync()
    {
        var dialog = new DialogViewModel(
            Text["disk.protected.title"], Text["disk.protected.text"], Text["disk.protected.confirm"], Text["dialog.cancel"]);
        if (await _ask(dialog))
        {
            await ScanAsync(readsProtected: true);
        }
    }

    private async Task ScanAsync(bool readsProtected)
    {
        if (SelectedDrive is not { } choice)
        {
            return;
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        _recentScans.Enqueue(now);
        while (now - _recentScans.Peek() > TimeSpan.FromMinutes(1))
        {
            _recentScans.Dequeue();
        }

        SuggestsLastResult = _recentScans.Count >= ManyScans && Tree is not null;

        using var scan = new CancellationTokenSource();
        _scan = scan;
        Report(new ScanProgress(0, 0));
        State = PageState.Loading;
        try
        {
            Tree = await _actions.ScanAsync(choice.Drive, readsProtected, new Progress<ScanProgress>(Report), scan.Token);
            _scanned = choice.Drive;
            HasReadProtected = readsProtected;
            RefreshUnread();
            State = PageState.Ready;
            if (Filter != DiskFilter.Everything)
            {
                await FindAsync();
            }
        }
        catch (OperationCanceledException)
        {
            State = Tree is null ? PageState.Empty : PageState.Ready;
        }
        catch (IOException)
        {
            State = PageState.Failed;
        }
        finally
        {
            _scan = null;
        }
    }

    [RelayCommand]
    private void Stop() => _scan?.Cancel();

    [RelayCommand]
    private void UseLastResult()
    {
        SuggestsLastResult = false;
        Stop();
    }

    [RelayCommand]
    private void DismissSuggestion() => SuggestsLastResult = false;

    [RelayCommand]
    private async Task FindAsync()
    {
        if (Tree is not { } tree || Filter == DiskFilter.Everything)
        {
            return;
        }

        _found = await _actions.FindAsync(tree, Filter, CancellationToken.None);
        RefreshFound();
    }

    [RelayCommand]
    private void Open(int node)
    {
        if (Tree is not { } tree || !tree.IsFolder(node))
        {
            return;
        }

        Folder = node;
        RefreshRows();
    }

    [RelayCommand]
    private void OpenParent()
    {
        if (Tree is { } tree && Folder != DiskTree.Root)
        {
            Open(tree.Parent(Folder));
        }
    }

    [RelayCommand]
    private void Toggle(DiskRow row)
    {
        if (!_expanded.Remove(row.Node))
        {
            _expanded.Add(row.Node);
        }

        RefreshRows();
    }

    [RelayCommand]
    private void ShowInFolder()
    {
        if (Tree is { } tree && Selected is { } node)
        {
            _actions.ShowInFolder(tree.FullPath(node));
        }
    }

    [RelayCommand]
    private Task RecycleAsync() => Tree is { } tree && Selected is { } node
        ? AskAndRecycleAsync(tree.Name(node), tree.Size(node), tree.FolderPath(node), tree.FullPath(node))
        : Task.CompletedTask;

    [RelayCommand]
    private Task RecycleFoundAsync(FoundRow row) => AskAndRecycleAsync(
        row.Name, row.Item.Size, row.Location, $@"{row.Location.TrimEnd('\\')}\{row.Name}");

    [RelayCommand]
    private void Uninstall(FoundRow row) => _actions.Uninstall(row.Item.ApplicationId ?? "");

    private async Task AskAndRecycleAsync(string name, long size, string location, string path)
    {
        var dialog = new DialogViewModel(
            Text["recycle.title"], Text["recycle.text"], Text["recycle.confirm"], Text["dialog.cancel"])
        {
            Facts =
            [
                new(Text["recycle.name"], name),
                new(Text["recycle.size"], Format.Size(size)),
                new(Text["recycle.location"], location),
            ],
        };
        if (await _ask(dialog))
        {
            await _actions.RecycleAsync(path, CancellationToken.None);
        }
    }

    private void RefreshUnread()
    {
        var unread = Tree is { } tree && _scanned is { } drive ? drive.Used - tree.Size(DiskTree.Root) : 0;
        Unread = unread > WorthReading ? Text.Format("disk.unread", ("size", Format.Size(unread))) : "";
    }

    private void Report(ScanProgress progress)
    {
        _progress = progress;
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(ProgressText));
    }
}
