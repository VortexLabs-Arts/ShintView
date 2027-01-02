using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Core.Settings;

namespace ShintView.App.ViewModels;

public sealed record DriveChoice(DiskDrive Drive, string Name, string Usage, double Percent, string Used, string Free, string Total)
{
    public override string ToString() => $"{Name}, {Usage}";
}

public sealed record Crumb(int Node, string Name, bool IsLast);

public sealed record FoundRow(
    FoundItem Item, string Name, string Location, string Size, string? SizeNote, string Date, bool CanUninstall, Protection Protection)
{
    public bool IsLocked => Protection.Kind != ProtectionKind.None;

    public bool IsInstalled => Protection.Kind == ProtectionKind.Application;

    public bool CanRecycle => !CanUninstall && !IsLocked;

    public string LockReason => DiskViewModel.ReasonOf(Protection);

    public override string ToString() => $"{Name}, {string.Join(' ', Size, SizeNote).Trim()}";
}

public sealed record Legend(string BrushKey, LiveText Text);

public sealed record DiskSelection(string Name, string Size, string Facts, string Path, string? Explanation, string Advice, string AdviceReason, Protection Protection)
{
    public bool IsLocked => Protection.Kind != ProtectionKind.None;

    public bool IsInstalled => Protection.Kind == ProtectionKind.Application;
}

internal sealed record DiskResult(DiskDrive Drive, DiskTree Tree, bool HasReadProtected, long Unread);

internal enum ScanKind
{
    Normal,
    Protected,
    FastOrNormal,
}

internal sealed class RunningScan : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<bool> _end = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public CancellationToken Token => _stop.Token;

    public Task<bool> End => _end.Task;

    public void Cancel() => _stop.Cancel();

    public void Finish(bool isRead) => _end.SetResult(isRead);

    public void Dispose() => _stop.Dispose();
}

public sealed partial class DiskViewModel : PageViewModel
{
    private const int ManyScans = 10;
    private const int SortedAtOnce = 20_000;
    private const long WorthReading = 1L << 30;

    private readonly IDiskActions _actions;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly HashSet<int> _expanded = [];
    private readonly Dictionary<string, DiskResult> _results = [];
    private readonly Queue<DateTime> _recentScans = new();
    private static readonly TimeSpan UninstallPace = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ElapsedPace = TimeSpan.FromSeconds(1);

    private readonly IRecycleBin? _bin;
    private readonly Preferences _preferences;
    private readonly TimeProvider _clock;
    private ScanProgress _progress = new(0, 0);
    private FoundItems _found = new([]);
    private ProtectedPlaces _places = ProtectedPlaces.None;
    private SortedFolders? _folders;
    private RunningScan? _scan;
    private long _scanStart;
    private int _stops;
    private CancellationTokenSource? _search;
    private double _searchPercent;
    private bool _isTranslating;
    private bool _isListingDrives;
    private bool _isRefreshingPlace;

    public DiskViewModel(IDiskActions actions, Func<DialogViewModel, Task<bool>> ask, TimeProvider? clock = null, IRecycleBin? bin = null, Preferences? preferences = null)
    {
        _preferences = preferences ?? new Preferences(new AppSettings());
        _bin = bin;
        _actions = actions;
        _ask = ask;
        _clock = clock ?? TimeProvider.System;
        Filters = DescribeFilters();
        State = PageState.Empty;
        MapDescription = Describe;
        MapSize = node => Tree is { } tree ? Format.Size(tree.Size(node)) : "";
        MapShare = node => Tree is { } tree ? ShareOf(tree, node) : "";
        SmallItems = tile =>
        [
            Text.Format("disk.small", ("count", Format.Count(tile.ItemCount)), ("size", Format.Size(tile.Size))),
            $"+ {Format.Count(tile.ItemCount)} ({Format.Size(tile.Size)})",
            $"+ {Format.Count(tile.ItemCount)}",
        ];
        _ = RefreshDrivesAsync();
    }

    public static IReadOnlyList<Legend> Legends { get; } =
    [
        .. Enum.GetValues<FileCategory>().Select(category => new Legend($"Map.{category}", new LiveText(CategoryKey(category)))),
    ];

    [ObservableProperty]
    public partial bool IsSearchingLeftovers { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<DriveChoice> Drives { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OffersFastScan), nameof(IsAnalyzeMain), nameof(HasDrive))]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
    public partial DriveChoice? SelectedDrive { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Choice<DiskFilter>> Filters { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMap), nameof(OffersToReadAll), nameof(IsWholePage), nameof(ShowsList), nameof(Asked))]
    public partial int FilterIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearch), nameof(ShowsMap), nameof(OffersToReadAll), nameof(IsWholePage), nameof(ShowsList), nameof(Asked))]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameHeader), nameof(DateHeader), nameof(SizeHeader))]
    public partial DiskOrder Order { get; private set; } = DiskOrder.BiggestFirst;

    [ObservableProperty]
    public partial DiskTree? Tree { get; private set; }

    [ObservableProperty]
    public partial int Folder { get; private set; }

    [ObservableProperty]
    public partial int Revision { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(ShowsSelection))]
    public partial int? Selected { get; set; }

    [ObservableProperty]
    public partial DiskSelection? Selection { get; private set; }

    [ObservableProperty]
    public partial DiskRows? Rows { get; private set; }

    [ObservableProperty]
    public partial DiskRow? SelectedRow { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Crumb> Crumbs { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FoundRow> Found { get; private set; } = [];

    [ObservableProperty]
    public partial string FoundNote { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing))]
    public partial bool IsSearching { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSelection))]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(ReadProtectedCommand))]
    public partial bool IsMoving { get; private set; }

    [ObservableProperty]
    public partial bool SuggestsLastResult { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReadProtected), nameof(OffersToReadAll))]
    public partial bool HasReadProtected { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReadProtected), nameof(OffersToReadAll))]
    public partial string Unread { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BinText))]
    public partial long? BinSize { get; private set; }

    public Func<IReadOnlyList<ProgramUsage>> Running { get; init; } = () => [];

    public Action<string> ShowInstalled { get; init; } = _ => { };

    public bool HasDrive => SelectedDrive is not null;

    public double MapPaneShare
    {
        get => _preferences.DiskMapShare;
        set => _preferences.DiskMapShare = Math.Clamp(value, 0.1, 0.9);
    }

    public DiskPane EnlargedPane
    {
        get => _preferences.EnlargedDiskPane;
        private set
        {
            _preferences.EnlargedDiskPane = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsMapEnlarged));
            OnPropertyChanged(nameof(AreFoldersEnlarged));
            OnPropertyChanged(nameof(IsWholePage));
        }
    }

    public bool IsMapEnlarged => EnlargedPane == DiskPane.Map;

    public bool AreFoldersEnlarged => EnlargedPane == DiskPane.Folders;

    public bool IsWholePage => EnlargedPane == DiskPane.None || !ShowsMap;

    public bool HasBin => _bin is not null;

    public string BinText => BinSize switch
    {
        null => Text["bin.unknown"],
        0 => Text["bin.empty"],
        { } size => Text.Format("bin.size", ("size", Format.Size(size))),
    };

    public DriveChoice? PreparedDrive => SelectedDrive ?? (Drives.Count > 0 ? Drives[0] : null);

    public bool CanReadProtected => Unread.Length > 0 && !HasReadProtected;

    public bool OffersToReadAll => CanReadProtected && ShowsMap;

    public Func<int, string> MapDescription { get; }

    public Func<int, string> MapSize { get; }

    public Func<int, string> MapShare { get; }

    public Func<Tile, IReadOnlyList<string>> SmallItems { get; }

    public bool HasSelection => Selected is not null;

    public bool ShowsSelection => HasSelection && !IsMoving;

    public bool HasSearch => !string.IsNullOrWhiteSpace(Search);

    public (int Filter, string Search) Asked => (FilterIndex, Search);

    public bool ShowsMap => IsReady && Filter == DiskFilter.Everything && !HasSearch;

    public bool ShowsList => IsReady && !ShowsMap;

    public bool OffersFastScan => IsEmpty && SelectedDrive?.Drive.IsNtfs == true;

    public bool IsAnalyzeMain => Tree is null && !OffersFastScan;

    public string AnalyzeText => Text[Tree is null ? "disk.analyze" : "disk.analyze.again"];

    public double ProgressPercent => _progress.Percent;

    public string ProgressText => Text.Format("disk.progress", ("count", Format.Count(_progress.Files)));

    public string ElapsedText
    {
        get
        {
            var elapsed = _clock.GetElapsedTime(_scanStart);
            return Text.Format("disk.elapsed", ("time", elapsed.ToString(elapsed < TimeSpan.FromHours(1) ? @"m\:ss" : @"h\:mm\:ss", Text.Culture)));
        }
    }

    public bool HasFound => Found.Count > 0;

    public bool FindsNothing => !HasFound && !IsSearching;

    public string SearchText => HasSearch ? Text["disk.search.running"] : Text.Format("disk.searching", ("percent", Format.Percent(_searchPercent)));

    public SortHeader NameHeader => Header(DiskSort.Name, "column.name");

    public SortHeader DateHeader => Header(DiskSort.Date, Filter == DiskFilter.Applications ? "column.installed" : "column.modified");

    public SortHeader SizeHeader => Header(DiskSort.Size, Filter == DiskFilter.Grown ? "column.growth" : "column.size");

    private string? SearchedName => FileSearch.ReadName(Search.Replace("*", "", StringComparison.Ordinal));

    private DiskResult? Result => SelectedDrive is { } choice ? _results.GetValueOrDefault(choice.Drive.Root) : null;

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
        var filter = FilterIndex;
        ShowDrives([.. Drives.Select(choice => choice.Drive)]);
        _isTranslating = true;
        Filters = DescribeFilters();
        FilterIndex = filter;
        _isTranslating = false;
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
            OnPropertyChanged(nameof(IsWholePage));
            OnPropertyChanged(nameof(OffersToReadAll));
            OnPropertyChanged(nameof(ShowsList));
            OnPropertyChanged(nameof(OffersFastScan));
            OnPropertyChanged(nameof(IsAnalyzeMain));
        }
    }

    partial void OnSelectedDriveChanged(DriveChoice? value)
    {
        if (!_isListingDrives)
        {
            ShowAnotherDrive();
        }
    }

    partial void OnTreeChanged(DiskTree? value)
    {
        OnPropertyChanged(nameof(IsAnalyzeMain));
        OnPropertyChanged(nameof(AnalyzeText));
        _expanded.Clear();
        _folders = value is null ? null : new SortedFolders(value, Order);
        Selected = null;
        Rows = null;
        Crumbs = [];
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

        SelectedRow = Rows?.Of(value);
        RefreshSelection();
    }

    partial void OnSelectedRowChanged(DiskRow? value)
    {
        if (value is not null)
        {
            Selected = value.Node;
        }
    }

    partial void OnFilterIndexChanged(int value)
    {
        if (value != 0 && HasSearch)
        {
            Search = "";
        }
        else if (!_isTranslating)
        {
            FindCommand.Execute(null);
        }
    }

    partial void OnSearchChanged(string oldValue, string newValue)
    {
        if (string.IsNullOrWhiteSpace(oldValue))
        {
            _found = new([]);
        }

        if (HasSearch && FilterIndex != 0)
        {
            FilterIndex = 0;
        }
        else
        {
            FindCommand.Execute(null);
        }
    }

    partial void OnOrderChanged(DiskOrder value)
    {
        if (Tree is not { } tree)
        {
            return;
        }

        _folders = new SortedFolders(tree, value);
        RefreshRows();
        if (HasSearch)
        {
            FindCommand.Execute(null);
        }
        else
        {
            RefreshFound();
        }
    }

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

    public async Task RefreshDrivesAsync()
    {
        var drives = await _actions.FindDrivesAsync();
        if (!drives.SequenceEqual(Drives.Select(choice => choice.Drive)))
        {
            ShowDrives(drives);
        }
    }

    public async Task RefreshPlaceAsync()
    {
        if (!_isRefreshingPlace)
        {
            _isRefreshingPlace = true;
            try
            {
                await Task.WhenAll(RefreshDrivesAsync(), RefreshBinAsync(), RefreshProtectedAsync());
            }
            finally
            {
                _isRefreshingPlace = false;
            }
        }
    }

    public async Task RefreshBinAsync()
    {
        if (_bin is not null)
        {
            BinSize = await _bin.MeasureAsync();
        }
    }

    public async Task<bool> PrepareAsync()
    {
        if (_scan is { } running)
        {
            return await running.End && Tree is not null;
        }

        SelectedDrive = PreparedDrive;
        return AnalyzeCommand.CanExecute(null)
            ? await ScanAsync(SelectedDrive?.Drive.Root, ScanKind.Normal, _ask) && Tree is not null
            : Tree is not null;
    }

    public Task<FoundItems> LookAsync(DiskFilter filter) => Tree is { } tree
        ? _actions.FindAsync(tree, filter, new Progress<double>(), CancellationToken.None)
        : Task.FromResult(new FoundItems([]));

    public async Task<IReadOnlyList<FoundItem>> RecycleAsync(IReadOnlyList<FoundItem> items)
    {
        var moved = new List<FoundItem>();
        var tree = Tree;
        IsMoving = true;
        try
        {
            foreach (var item in items)
            {
                if (!IsLocked(item) && await _actions.RecycleAsync(PathOf(item), [], item) == RecycleResult.Done)
                {
                    moved.Add(item);
                    Forget(tree, item);
                }
            }
        }
        finally
        {
            IsMoving = false;
        }

        await RefreshBinAsync();
        return moved;
    }

    public bool IsLocked(FoundItem item) => ProtectionOf(item).Kind != ProtectionKind.None;

    internal static string ReasonOf(Protection protection) => protection switch
    {
        { Kind: ProtectionKind.Application, Application: { } name } => Text.Format("protected.application", ("application", name)),
        { Kind: ProtectionKind.Application } => Text["protected.applications"],
        { Kind: ProtectionKind.Antivirus } => Text["protected.antivirus"],
        _ => Text["delete.keep.text"],
    };

    private Protection ProtectionOf(FoundItem item) => item.ApplicationId is null ? _places.Of(PathOf(item)) : default;

    private async Task RefreshProtectedAsync()
    {
        try
        {
            var places = await _actions.FindProtectedAsync();
            if (!places.IsSameAs(_places))
            {
                _places = places;
                RefreshSelection();
                RefreshFound();
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            System.Diagnostics.Trace.TraceWarning("The protected places were not read: {0}", error.Message);
        }
    }

    private void ShowDrives(IReadOnlyList<DiskDrive> drives)
    {
        foreach (var gone in _results.Values.Where(result => !drives.Any(drive => IsSame(drive, result.Drive))).ToArray())
        {
            _results.Remove(gone.Drive.Root);
        }

        var root = SelectedDrive?.Drive.Root;
        _isListingDrives = true;
        Drives =
        [
            .. drives.Select(DescribeDrive),
        ];
        SelectedDrive = Drives.FirstOrDefault(choice => choice.Drive.Root == root) ?? (Drives.Count == 1 ? Drives[0] : null);
        _isListingDrives = false;
        if (SelectedDrive?.Drive.Root != root || Result?.Tree != Tree)
        {
            ShowAnotherDrive();
        }
    }

    private static DriveChoice DescribeDrive(DiskDrive drive)
    {
        var percent = 100.0 * drive.Used / drive.Total;
        var shown = percent is > 0 and < 100 ? Math.Clamp(Math.Round(percent), 1, 99) : percent;
        return new DriveChoice(
            drive,
            $"{drive.Label} ({drive.Root[..2]})",
            Text.Format("measure.used", ("used", Format.Size(drive.Used)), ("total", Format.Size(drive.Total))),
            percent,
            WithShare(drive.Used, shown),
            WithShare(drive.Total - drive.Used, 100 - shown),
            Format.Size(drive.Total));

        static string WithShare(long size, double percent) =>
            Text.Format("disk.space.share", ("size", Format.Size(size)), ("percent", Format.Percent(percent)));
    }

    private static bool IsSame(DiskDrive drive, DiskDrive other) => drive.Root == other.Root && drive.Serial == other.Serial && drive.Total == other.Total;

    private void ShowAnotherDrive()
    {
        SuggestsLastResult = false;
        Search = "";
        FilterIndex = 0;
        ShowResult();
    }

    private void ShowResult()
    {
        Tree = Result?.Tree;
        HasReadProtected = Result?.HasReadProtected == true;
        RefreshUnread();
        State = _scan is not null ? PageState.Loading : Tree is null ? PageState.Empty : PageState.Ready;
    }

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
        if (Tree is not { } tree || _folders is not { } folders)
        {
            return;
        }

        RefreshCrumbs(tree);
        int[] open = [Folder, .. _expanded];
        if (folders.CountToSort(open) > SortedAtOnce)
        {
            _ = SortAsync(folders, open);
            return;
        }

        folders.Sort(open);
        var selected = Selected;
        Rows = new DiskRows(tree, folders, Folder, _expanded);
        Selected = selected;
        SelectedRow = Rows.Of(selected);
    }

    private async Task SortAsync(SortedFolders folders, int[] open)
    {
        await Task.Run(() => folders.Sort(open));
        if (_folders == folders)
        {
            RefreshRows();
        }
    }

    private void RefreshCrumbs(DiskTree tree)
    {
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

    private void RefreshSelection()
    {
        if (Tree is not { } tree || Selected is not { } node)
        {
            Selection = null;
            return;
        }

        var path = tree.FullPath(node);
        var protection = _places.Of(path);
        var (advice, reason) = KnownFolders.AdviceFor(path) == DeletionAdvice.WindowsCanClean ? ("delete.windows.title", Text["delete.windows.text"])
            : protection.Kind != ProtectionKind.None ? ("delete.keep.title", ReasonOf(protection))
            : ("delete.check.title", Text["delete.check.text"]);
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
            Text[advice],
            reason,
            protection);
    }

    private void RefreshFound()
    {
        Found = new FoundRows(HasSearch ? _found.Items : Order.Of(_found.Items), Describe);
        FoundNote = HasSearch ? SearchNote()
            : _found.ComparedWith is { } date ? Text.Format("disk.filter.grown.since", ("date", Format.Date(date)))
            : Text[$"{FilterKey(Filter)}.note"];
        OnPropertyChanged(nameof(HasFound));
        OnPropertyChanged(nameof(FindsNothing));
        OnPropertyChanged(nameof(SizeHeader));
        OnPropertyChanged(nameof(DateHeader));
        OnPropertyChanged(nameof(SearchText));
    }

    private string SearchNote() => SearchedName is null ? Text["disk.search.short"]
        : IsSearching && _found.Items.Count == 0 ? ""
        : _found.Total > _found.Items.Count ? Text.Format(
            "disk.search.many", ("count", Format.Count(_found.Total)), ("shown", Format.Count(_found.Items.Count)))
        : Text.Format("disk.search.count", ("count", Format.Count(_found.Total)));

    private SortHeader Header(DiskSort sort, string key) => SortHeader.Of(Order, sort, key, SortByCommand);

    private FoundRow Describe(FoundItem item) => new(
        item,
        item.Name,
        item.Copy is { } copy
            ? Text.Format("disk.copy", ("number", $"{copy.Number}"), ("count", $"{copy.Count}"), ("location", item.Location))
            : item.Location,
        item.Growth is { } growth ? $"+{Format.Size(growth)}" : item.Size > 0 ? Format.Size(item.Size) : "",
        item.IsEstimated ? Text["disk.size.estimated"]
            : item is { ApplicationId: not null, Size: 0 } ? Text["disk.size.unknown"]
            : null,
        item.Modified is { } date ? Format.Date(date) : "",
        CanUninstall: item.ApplicationId is not null,
        ProtectionOf(item));

    private static string PathOf(FoundItem item) => $@"{item.Location.TrimEnd('\\')}\{item.Name}";

    [RelayCommand]
    private void EnlargeMap() => EnlargedPane = IsMapEnlarged ? DiskPane.None : DiskPane.Map;

    [RelayCommand]
    private void EnlargeFolders() => EnlargedPane = AreFoldersEnlarged ? DiskPane.None : DiskPane.Folders;

    private bool CanAnalyze() => SelectedDrive is not null && !IsMoving;

    private bool CanReadEverything() => !IsMoving;

    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private Task<bool> AnalyzeAsync() => HasReadProtected ? AnalyzeFastAsync() : ScanAsync(SelectedDrive?.Drive.Root, ScanKind.Normal, _ask);

    [RelayCommand]
    private Task<bool> AnalyzeFastAsync() => ScanAsync(SelectedDrive?.Drive.Root, ScanKind.FastOrNormal, _ask);

    [RelayCommand(CanExecute = nameof(CanReadEverything))]
    private Task<bool> ReadProtectedAsync() => ReadProtectedAsync(_ask);

    public async Task<bool> ReadProtectedAsync(Func<DialogViewModel, Task<bool>> confirm)
    {
        var dialog = new DialogViewModel(
            Text["disk.protected.title"], Text["disk.protected.text"], Text["disk.protected.confirm"], Text["dialog.cancel"]);
        if (IsMoving || !await confirm(dialog))
        {
            return false;
        }

        SelectedDrive = PreparedDrive;
        return await ScanAsync(SelectedDrive?.Drive.Root, ScanKind.Protected, confirm);
    }

    private async Task<bool> ScanAsync(string? root, ScanKind kind, Func<DialogViewModel, Task<bool>> confirm)
    {
        while (_scan is { } running)
        {
            if (!await confirm(new DialogViewModel(
                Text["disk.running.title"], Text["disk.running.text"], Text["disk.running.confirm"], Text["disk.running.keep"])))
            {
                return false;
            }

            var stops = _stops;
            if (_scan == running)
            {
                running.Cancel();
            }

            await running.End;
            if (stops != _stops)
            {
                return false;
            }
        }

        var isRead = await ReadAsync(root, kind);
        if (isRead is null)
        {
            await ShowFailureAsync(kind);
            return false;
        }

        ShowResult();
        if (isRead.Value && ShowsList)
        {
            await FindAsync();
        }

        return isRead.Value;
    }

    // True once read, false when stopped, null when the disk could not be read.
    private async Task<bool?> ReadAsync(string? root, ScanKind kind)
    {
        bool? isRead = false;
        using var scan = new RunningScan();
        _scan = scan;
        CountScan();
        _scanStart = _clock.GetTimestamp();
        Report(scan, new ScanProgress(0, 0));
        _ = ShowElapsedAsync(scan);
        State = PageState.Loading;
        try
        {
            await RefreshDrivesAsync();
            var drive = Drives.FirstOrDefault(choice => choice.Drive.Root == root)?.Drive ?? throw new IOException($"{root} is gone.");
            var (tree, readsProtected) = await ReadAsync(drive, kind, scan);
            await RefreshProtectedAsync();
            scan.Token.ThrowIfCancellationRequested();
            _results[drive.Root] = new DiskResult(
                drive, tree, readsProtected, Unread: drive.IsNtfs ? drive.Used - tree.Size(DiskTree.Root) : 0);
            isRead = true;
        }
        catch (Exception error) when (error is OperationCanceledException || (error is IOException && scan.Token.IsCancellationRequested))
        {
        }
        catch (IOException)
        {
            isRead = null;
        }
        finally
        {
            _scan = null;
            scan.Finish(isRead == true);
        }

        return isRead;
    }

    private async Task<(DiskTree Tree, bool HasReadProtected)> ReadAsync(DiskDrive drive, ScanKind kind, RunningScan scan)
    {
        var progress = new Progress<ScanProgress>(progress => Report(scan, progress));
        if (kind != ScanKind.Normal)
        {
            try
            {
                return (await _actions.ScanAsync(drive, readsProtected: true, progress, scan.Token), true);
            }
            catch (Exception error) when (kind == ScanKind.FastOrNormal
                && !scan.Token.IsCancellationRequested
                && error is (OperationCanceledException or IOException))
            {
                Report(scan, new ScanProgress(0, 0));
            }
        }

        return (await _actions.ScanAsync(drive, readsProtected: false, progress, scan.Token), false);
    }

    private async Task ShowElapsedAsync(RunningScan scan)
    {
        while (_scan == scan)
        {
            OnPropertyChanged(nameof(ElapsedText));
            await Task.Delay(ElapsedPace, _clock);
        }
    }

    private void CountScan()
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        _recentScans.Enqueue(now);
        while (now - _recentScans.Peek() > TimeSpan.FromMinutes(1))
        {
            _recentScans.Dequeue();
        }

        SuggestsLastResult = _recentScans.Count >= ManyScans && Tree is not null;
    }

    private async Task ShowFailureAsync(ScanKind kind)
    {
        State = kind == ScanKind.Protected && Tree is not null ? PageState.Ready : PageState.Failed;
        if (IsReady)
        {
            await _ask(new DialogViewModel(
                Text["disk.protected.failed.title"], Text["disk.protected.failed.text"], Text["dialog.understood"]));
        }
    }

    [RelayCommand]
    private void Stop()
    {
        _stops++;
        _scan?.Cancel();
    }

    public void Release()
    {
        Stop();
        _search?.Cancel();
        _results.Clear();
        _found = new([]);
        ShowAnotherDrive();
        RefreshFound();
    }

    [RelayCommand]
    private void UseLastResult()
    {
        SuggestsLastResult = false;
        Stop();
    }

    [RelayCommand]
    private void DismissSuggestion() => SuggestsLastResult = false;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task FindAsync()
    {
        _search?.Cancel();
        _found = HasSearch && SearchedName is not null ? _found : new([]);
        ReportSearch(0);
        if (Tree is not { } tree || (HasSearch ? SearchedName is null : Filter == DiskFilter.Everything))
        {
            RefreshFound();
            return;
        }

        using var search = new CancellationTokenSource();
        _search = search;
        IsSearching = true;
        RefreshFound();
        try
        {
            var found = SearchedName is { } name
                ? await Task.Run(() => new FileSearch(null, IsOld: false, name) { IncludesFolders = true }
                    .In(tree, _clock.GetUtcNow().UtcDateTime, Order, search.Token))
                : await _actions.FindAsync(tree, Filter, new Progress<double>(ReportSearch), search.Token);
            if (_search == search)
            {
                _found = found;
            }
        }
        catch (OperationCanceledException) when (search.IsCancellationRequested)
        {
        }
        finally
        {
            if (_search == search)
            {
                _search = null;
                IsSearching = false;
                RefreshFound();
            }
        }
    }

    [RelayCommand]
    private void SortBy(DiskSort sort) => Order = Order.Press(sort);

    [RelayCommand]
    private void ClearSearch() => Search = "";

    [RelayCommand]
    private void ShowOnMap(FoundRow row)
    {
        if (Tree is { } tree && row.Item.Node is { } node && node != DiskTree.Root && !tree.Is(node, NodeKinds.Removed))
        {
            Search = "";
            FilterIndex = 0;
            Open(tree.Parent(node));
            Selected = node;
        }
    }

    [RelayCommand]
    private void OpenBin() => _bin?.Open();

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
        ? AskAndRecycleAsync(DiskFinder.Describe(tree, node))
        : Task.CompletedTask;

    [RelayCommand]
    private Task RecycleFoundAsync(FoundRow row) => AskAndRecycleAsync(row.Item);

    [RelayCommand]
    private void SeeInstalled(Protection protection) => ShowInstalled(protection.Application ?? "");

    [RelayCommand]
    private Task<bool> UninstallAsync(FoundRow row) => UninstallAsync(row.Item, _ask);

    public async Task<IReadOnlyList<FoundItem>> FindApplicationsAsync()
    {
        try
        {
            return await _actions.FindApplicationsAsync();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            System.Diagnostics.Trace.TraceWarning("The installed applications were not read: {0}", error.Message);
            return [];
        }
    }

    public async Task<bool> UninstallAsync(FoundItem application, Func<DialogViewModel, Task<bool>> confirm, string? warning = null)
    {
        var applications = await FindApplicationsAsync();
        var dialog = new DialogViewModel(
            Text.Format("uninstall.title", ("name", application.Name)), $"{Text["uninstall.text"]}\n\n{Text["sheet.files"]}", Text["disk.uninstall"], Text["dialog.cancel"])
        {
            Warning = warning,
            Facts =
            [
                new(Text["sheet.publisher"], application.Publisher ?? Text["sheet.publisher.unknown"]),
                .. application.InstallFolder is { } folder ? (DialogFact[])[new(Text["sheet.location"], folder)] : [],
                .. VersionFacts.Of(
                    applications.FirstOrDefault(item => item.ApplicationId == application.ApplicationId) ?? application, applications, Running()),
                .. application.Size > 0 ? (DialogFact[])[new(Text["column.size"], Format.Size(application.Size))] : [],
            ],
        };
        if (!await confirm(dialog))
        {
            return false;
        }

        var result = await _actions.UninstallAsync(application.ApplicationId ?? "");
        if (result == UninstallResult.Opened)
        {
            _ = ForgetUninstalledAsync(looks: 20);
            _ = new LeftoverSearch(_actions, _ask, RecycleLeftoverAsync, isSearching => IsSearchingLeftovers = isSearching, _clock).FollowAsync(application);
        }

        DialogViewModel? problem = result switch
        {
            UninstallResult.AlreadyOpen => new(Text["uninstall.open.title"], Text["uninstall.open.text"], Text["dialog.understood"]),
            UninstallResult.Failed => new(Text["uninstall.failed.title"], Text["uninstall.failed.text"], Text["dialog.understood"]),
            _ => null,
        };
        if (problem is not null)
        {
            await _ask(problem);
        }

        return result == UninstallResult.Opened;
    }

    // An uninstaller often removes its program from the list a moment after its window closes, or never shows a window.
    public async Task ForgetUninstalledAsync(int looks = 2)
    {
        while (Filter == DiskFilter.Applications && HasFound)
        {
            var installed = await _actions.FindInstalledAsync();
            var left = _found.Items.Where(item => item.ApplicationId is not { } id || installed.Contains(id)).ToArray();
            if (left.Length < _found.Items.Count)
            {
                _found = _found with { Items = left };
                RefreshFound();
            }

            if (--looks == 0)
            {
                return;
            }

            await Task.Delay(UninstallPace, _clock);
        }
    }

    private async Task<RecycleResult> RecycleLeftoverAsync(Leftover leftover)
    {
        var tree = Tree;
        IsMoving = true;
        try
        {
            var result = await _actions.RecycleAsync(leftover.Path, []);
            if (result is RecycleResult.Done or RecycleResult.Erased && tree?.Find(leftover.Path) is { } node)
            {
                Forget(tree, DiskFinder.Describe(tree, node));
            }

            return result;
        }
        finally
        {
            IsMoving = false;
            await RefreshBinAsync();
        }
    }

    private async Task AskAndRecycleAsync(FoundItem item)
    {
        var dialog = new DialogViewModel(
            Text["recycle.title"], Text["recycle.text"], Text["recycle.confirm"], Text["dialog.cancel"])
        {
            Facts =
            [
                new(Text["recycle.name"], item.Name),
                new(Text["recycle.size"], Format.Size(item.Size)),
                new(Text["recycle.location"], item.Location),
            ],
        };
        if (!await _ask(dialog))
        {
            return;
        }

        var tree = Tree;
        string[] otherCopies = item.Copy is null
            ? []
            : [.. _found.Items.Where(other => other.Copy?.Group == item.Copy.Group && other != item).Select(PathOf)];
        IsMoving = true;
        RecycleResult result;
        try
        {
            result = await _actions.RecycleAsync(PathOf(item), otherCopies);
        }
        finally
        {
            IsMoving = false;
        }

        if (result == RecycleResult.Done)
        {
            Forget(tree, item);
            await RefreshBinAsync();
            return;
        }

        if (result == RecycleResult.Erased)
        {
            Forget(tree, item);
            await _ask(new DialogViewModel(Text["recycle.erased.title"], Text["recycle.erased.text"], Text["dialog.understood"]));
            return;
        }

        if (result == RecycleResult.Locked)
        {
            await RefreshProtectedAsync();
        }

        await _ask(new DialogViewModel(
            Text["recycle.refused.title"],
            result == RecycleResult.Locked && ProtectionOf(item) is { Kind: not (ProtectionKind.None or ProtectionKind.Needed) } protection
                ? ReasonOf(protection)
                : Text[RefusalKey(result)],
            Text["dialog.understood"]));
    }

    private void Forget(DiskTree? tree, FoundItem item)
    {
        if (tree is null || item.Node is not { } node || node >= tree.Count || tree.FullPath(node) != PathOf(item))
        {
            return;
        }

        tree.Remove(node);
        if (tree != Tree)
        {
            return;
        }

        _found = _found with { Items = DuplicateFinder.Renumber([.. _found.Items.Where(found => found.Node is not { } other || !tree.Is(other, NodeKinds.Removed))]) };
        _folders = new SortedFolders(tree, Order);
        Revision++;
        Selected = null;
        if (tree.Is(Folder, NodeKinds.Removed))
        {
            Folder = tree.Parent(node);
        }

        RefreshRows();
        RefreshFound();
        if (HasSearch)
        {
            FindCommand.Execute(null);
        }
    }

    internal static string RefusalKey(RecycleResult result) => result switch
    {
        RecycleResult.Locked => "recycle.refused.locked",
        RecycleResult.NotThere => "recycle.refused.gone",
        RecycleResult.TooBigForTheBin => "recycle.refused.big",
        RecycleResult.TooLongForTheBin => "recycle.refused.long",
        RecycleResult.Changed => "recycle.refused.changed",
        RecycleResult.NoBinOnThisDrive => "recycle.refused.nobin",
        RecycleResult.InUse => "recycle.refused.inuse",
        RecycleResult.LastCopy => "recycle.refused.lastcopy",
        RecycleResult.OnlyOnline => "recycle.refused.online",
        RecycleResult.Link => "recycle.refused.link",
        RecycleResult.Erased => "recycle.erased.text",
        _ => "recycle.refused.windows",
    };

    private void RefreshUnread()
    {
        Unread = Result is { Unread: > WorthReading and var unread } ? Text.Format("disk.unread", ("size", Format.Size(unread))) : "";
    }

    private void ReportSearch(double percent)
    {
        _searchPercent = percent;
        OnPropertyChanged(nameof(SearchText));
    }

    private void Report(RunningScan scan, ScanProgress progress)
    {
        if (_scan != scan)
        {
            return;
        }

        _progress = progress;
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(ProgressText));
    }
}
