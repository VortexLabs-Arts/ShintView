using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Measures;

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
    string CloseLabel);

public sealed partial class ProgramsViewModel : PageViewModel
{
    private readonly IProgramActions _actions;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly HashSet<string> _expanded = [];
    private readonly HashSet<string> _closing = [];
    private IReadOnlyList<ProgramUsage> _programs = [];

    public ProgramsViewModel(IProgramActions actions, Func<DialogViewModel, Task<bool>> ask)
    {
        _actions = actions;
        _ask = ask;
    }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsByName), nameof(SortsByProcessor), nameof(SortsByMemory), nameof(SortsByDisk))]
    public partial ProgramSort Sort { get; private set; } = ProgramSort.Memory;

    [ObservableProperty]
    public partial bool IsDescending { get; private set; } = true;

    [ObservableProperty]
    public partial IReadOnlyList<ProgramRow> Rows { get; private set; } = [];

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
    }

    protected override void OnLanguageChanged()
    {
        if (State != PageState.Loading)
        {
            Refresh();
        }

        base.OnLanguageChanged();
    }

    partial void OnSearchChanged(string value) => Refresh();

    private void Refresh()
    {
        var rows = new List<ProgramRow>();
        foreach (var program in Ordered(_programs.Where(Matches)))
        {
            rows.Add(GroupRow(program));
            if (_expanded.Contains(program.Id))
            {
                rows.AddRange(program.Processes.OrderByDescending(process => process.MemoryBytes).Select(ProcessRow));
            }
        }

        Rows = rows;
        NothingFound = Text.Format("programs.empty", ("search", Search));
        State = rows.Count > 0 ? PageState.Ready : PageState.Empty;
    }

    private static ProgramRow ProcessRow(ProcessUsage process) => new(
        "",
        process.Name,
        "",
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
            Text[program.Lock == ProgramLock.ShintView ? "programs.lock.shintview" : "programs.lock.windows"],
            Text.Format("programs.close.named", ("program", program.Name)));
    }

    [RelayCommand]
    private void SortBy(ProgramSort sort)
    {
        IsDescending = Sort == sort ? !IsDescending : sort != ProgramSort.Name;
        Sort = sort;
        Refresh();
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
    private async Task CloseAsync(ProgramRow row, CancellationToken cancellation)
    {
        _closing.Add(row.Id);
        Refresh();
        try
        {
            if (await _actions.CloseAsync(row.Id, cancellation))
            {
                return;
            }

            var dialog = new DialogViewModel(
                Text.Format("programs.force.title", ("program", row.Name)),
                Text["programs.force.text"],
                Text["programs.force.confirm"],
                Text["programs.force.cancel"]);
            if (await _ask(dialog))
            {
                await _actions.ForceCloseAsync(row.Id, cancellation);
            }
        }
        finally
        {
            _closing.Remove(row.Id);
            Refresh();
        }
    }
}
