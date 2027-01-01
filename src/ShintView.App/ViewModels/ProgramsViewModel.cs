using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public enum ProgramSort
{
    Name,
    Processor,
    Memory,
    Disk,
}

public sealed record ProgramRow(
    string Id,
    string Name,
    string Initial,
    Bitmap? Picture,
    string Count,
    string Processor,
    string Memory,
    string Disk,
    bool IsGroup,
    bool CanExpand,
    bool IsExpanded,
    bool CanClose,
    bool IsLocked,
    bool IsClosing,
    string LockReason,
    string CloseLabel)
{
    public override string ToString() => $"{Name}, {Processor}, {Memory}";
}

public sealed class ProgramSlot(string key, ProgramRow row) : Slot<ProgramRow>(key, row);

public sealed partial class ProgramsViewModel : PageViewModel
{
    private readonly IProgramActions _actions;
    private readonly ProgramPictures _pictures;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly AssistantServices? _services;
    private readonly HashSet<string> _expanded = [];
    private readonly HashSet<string> _closing = [];
    private IReadOnlyList<ProgramUsage> _programs = [];

    public ProgramsViewModel(
        IProgramActions actions,
        ProgramPictures pictures,
        Func<DialogViewModel, Task<bool>> ask,
        AssistantServices? services,
        Action<AcceptedAction> remember,
        InstalledViewModel installed,
        ISoftwareUpdates? software)
    {
        Installed = installed;
        Software = software is null ? null : new SoftwareUpdatesViewModel(software, ask);
        _actions = actions;
        _pictures = pictures;
        _ask = ask;
        _services = services;
        Startup = services is null ? null : new StartupViewModel(
            services.Startup, pictures, ask, remember, entry => _ = OpenSheetAsync(entry.ProgramId, entry.Name, entry.Publisher));
    }

    public StartupViewModel? Startup { get; }

    public InstalledViewModel Installed { get; }

    public SoftwareUpdatesViewModel? Software { get; }

    public bool HasSoftware => Software is not null;

    public bool HasStartup => Startup is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsStartup), nameof(ShowsInstalled), nameof(ShowsSoftware), nameof(ShowsPrograms), nameof(ShowsSearch), nameof(Asked))]
    public partial int TabIndex { get; set; }

    [ObservableProperty]
    public partial ProgramSheetViewModel? Sheet { get; private set; }

    public bool ShowsStartup => HasStartup && TabIndex == 1;

    public bool ShowsInstalled => TabIndex == 2;

    public bool ShowsSoftware => TabIndex == 3;

    public bool ShowsSearch => ShowsPrograms || ShowsInstalled;

    public (int Tab, string Search) Asked => (TabIndex, Search);

    public bool ShowsPrograms => !ShowsStartup && !ShowsInstalled && !ShowsSoftware;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Asked))]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsByName), nameof(SortsByProcessor), nameof(SortsByMemory), nameof(SortsByDisk))]
    public partial ProgramSort Sort { get; private set; } = ProgramSort.Memory;

    [ObservableProperty]
    public partial bool IsDescending { get; private set; } = true;

    public ObservableCollection<ProgramSlot> Slots { get; } = [];

    public IReadOnlyList<ProgramRow> Rows => [.. Slots.Select(slot => slot.Content)];

    public bool KeepsOrder { get; set; }

    [ObservableProperty]
    public partial string NothingFound { get; private set; } = "";

    public bool SortsByName => Sort == ProgramSort.Name;

    public bool SortsByProcessor => Sort == ProgramSort.Processor;

    public bool SortsByMemory => Sort == ProgramSort.Memory;

    public bool SortsByDisk => Sort == ProgramSort.Disk;

    public void Show(IReadOnlyList<ProgramUsage> programs)
    {
        _programs = programs;
        Refresh();
        Sheet?.Refresh(programs);
    }

    public Task OpenSheetAsync(string programId) => _programs.FirstOrDefault(program => program.Id == programId) is { } program
        ? OpenSheetAsync(programId, program.Name, publisher: null)
        : Task.CompletedTask;

    public async Task OpenSheetAsync(FoundItem application)
    {
        if (_services is not null)
        {
            var all = await Installed.FindAsync();
            ShowSheet(null, application.Name, await _services.Cards.FindAsync(application.InstallFolder, application.Publisher), application.Icon, application, all);
        }
    }

    public Task RefreshAsync() => Task.WhenAll(
        Startup?.LoadAsync() ?? Task.CompletedTask, ShowsInstalled ? Installed.LoadAsync() : Task.CompletedTask);

    public Task<bool> CloseAsync(ProgramUsage program, Func<DialogViewModel, Task<bool>> confirm, CancellationToken cancellation) =>
        CloseAsync(program.Id, program.Name, confirm, cancellation);

    public static string? LockReasonOf(ProgramLock programLock) => programLock switch
    {
        ProgramLock.None => null,
        ProgramLock.ShintView => Text["programs.lock.shintview"],
        ProgramLock.Protected => Text["programs.lock.protected"],
        _ => Text["programs.lock.windows"],
    };

    protected override void OnLanguageChanged()
    {
        if (State != PageState.Loading)
        {
            Refresh();
        }

        base.OnLanguageChanged();
    }

    partial void OnSearchChanged(string value)
    {
        Installed.Search = value;
        Refresh();
    }

    partial void OnTabIndexChanged(int value)
    {
        Search = "";
        _ = RefreshAsync();
    }

    public IReadOnlyList<ProgramUsage> Running => _programs;

    private async Task OpenSheetAsync(string? programId, string name, string? publisher)
    {
        if (_services is not null)
        {
            var card = programId is null ? new ProgramCard(publisher, null) : await _services.Cards.ReadAsync(programId);
            var all = programId is null ? [] : await Installed.FindAsync();
            ShowSheet(programId, name, card, programId, programId is null ? null : ApplicationVersions.OwnerOf(programId, all), all);
        }
    }

    private void ShowSheet(
        string? programId, string name, ProgramCard card, string? picture, FoundItem? application, IReadOnlyList<FoundItem> applications) => Sheet = new ProgramSheetViewModel(
        programId,
        name,
        _programs,
        card,
        picture is null ? null : _pictures[picture],
        _services!.Browser,
        () => Sheet = null,
        CloseFromSheetCommand)
    {
        Application = application,
        Applications = applications,
    };

    private void Refresh()
    {
        var rows = new List<(string, ProgramRow)>();
        foreach (var program in Ordered(_programs.Where(Matches)))
        {
            rows.Add((program.Id, GroupRow(program)));
            if (_expanded.Contains(program.Id))
            {
                rows.AddRange(program.Processes
                    .OrderByDescending(process => process.MemoryBytes)
                    .Select((process, index) => ($"{program.Id}|{index}", ProcessRow(process))));
            }
        }

        Slots.Update(rows, (key, row) => new ProgramSlot(key, row));
        NothingFound = Text.Format("programs.empty", ("search", Search));
        State = rows.Count > 0 ? PageState.Ready : PageState.Empty;
    }

    private static ProgramRow ProcessRow(ProcessUsage process) => new(
        "",
        process.Name,
        "",
        null,
        "",
        Format.SmallPercent(process.ProcessorPercent),
        Format.Size(process.MemoryBytes),
        Format.Speed(process.DiskBytesPerSecond),
        IsGroup: false,
        CanExpand: false,
        IsExpanded: false,
        CanClose: false,
        IsLocked: false,
        IsClosing: false,
        "",
        "");

    private bool Matches(ProgramUsage program) =>
        program.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private IOrderedEnumerable<ProgramUsage> Ordered(IEnumerable<ProgramUsage> programs)
    {
        if (KeepsOrder)
        {
            var places = Slots.Select((slot, index) => (slot.Key, index)).ToDictionary();
            return programs.OrderBy(program => places.GetValueOrDefault(program.Id, int.MaxValue));
        }

        Func<ProgramUsage, IComparable> key = Sort switch
        {
            ProgramSort.Name => program => program.Name,
            ProgramSort.Processor => program => program.ProcessorPercent,
            ProgramSort.Memory => program => program.MemoryBytes,
            _ => program => program.DiskBytesPerSecond,
        };
        return IsDescending ? programs.OrderByDescending(key) : programs.OrderBy(key);
    }

    private ProgramRow GroupRow(ProgramUsage program)
    {
        var isLocked = program.Lock != ProgramLock.None;
        return new ProgramRow(
            program.Id,
            program.Name,
            program.Name[..1],
            _pictures[program.Id],
            program.Processes.Count > 1 ? Format.Count(program.Processes.Count) : "",
            Format.SmallPercent(program.ProcessorPercent),
            Format.Size(program.MemoryBytes),
            Format.Speed(program.DiskBytesPerSecond),
            IsGroup: true,
            CanExpand: program.Processes.Count > 1,
            IsExpanded: _expanded.Contains(program.Id),
            CanClose: !isLocked && !_closing.Contains(program.Id),
            IsLocked: isLocked,
            IsClosing: _closing.Contains(program.Id),
            LockReasonOf(program.Lock) ?? "",
            Text.Format("programs.close.named", ("program", program.Name)));
    }

    [RelayCommand]
    private void SortBy(ProgramSort sort)
    {
        IsDescending = Sort == sort ? !IsDescending : sort != ProgramSort.Name;
        Sort = sort;
        var keepsOrder = KeepsOrder;
        KeepsOrder = false;
        Refresh();
        KeepsOrder = keepsOrder;
    }

    [RelayCommand]
    private void Toggle(ProgramRow row)
    {
        if (!_expanded.Remove(row.Id))
        {
            _expanded.Add(row.Id);
        }

        Refresh();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CloseAsync(ProgramRow row, CancellationToken cancellation) =>
        await CloseAsync(row.Id, row.Name, _ask, cancellation);

    [RelayCommand]
    private async Task CloseFromSheetAsync(CancellationToken cancellation)
    {
        if (Sheet?.Program is { } program)
        {
            Sheet = null;
            await CloseAsync(program, _ask, cancellation);
        }
    }

    private async Task<bool> CloseAsync(string id, string name, Func<DialogViewModel, Task<bool>> confirm, CancellationToken cancellation)
    {
        _closing.Add(id);
        Refresh();
        try
        {
            if (await _actions.CloseAsync(id, cancellation))
            {
                return true;
            }

            var dialog = new DialogViewModel(
                Text.Format("programs.force.title", ("program", name)),
                Text["programs.force.text"],
                Text["programs.force.confirm"],
                Text["programs.force.cancel"]);
            return await confirm(dialog) && await _actions.ForceCloseAsync(id, cancellation);
        }
        finally
        {
            _closing.Remove(id);
            Refresh();
        }
    }
}
