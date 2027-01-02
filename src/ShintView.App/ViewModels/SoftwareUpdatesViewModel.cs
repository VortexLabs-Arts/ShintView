using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public enum UpdateStage
{
    Offered,
    Waiting,
    Running,
    Ended,
}

public sealed partial class SoftwareUpdateRow(SoftwareUpdate update) : ObservableObject
{
    public SoftwareUpdate Update => update;

    public string Name => update.Name;

    public string Initial => Name[..1];

    public string Versions => Texts.Current.Format("software.versions", ("old", update.Version), ("new", update.NewVersion));

    public string UpdateLabel => Texts.Current.Format("software.update.named", ("name", Name));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(HasStatus), nameof(IsRunning), nameof(HasEnded), nameof(Level), nameof(CanUpdate))]
    public partial UpdateStage Stage { get; set; }

    public SoftwareOutcome Outcome { get; private set; }

    public bool IsUpdated => HasEnded && Outcome is SoftwareOutcome.Updated or SoftwareOutcome.AfterRestart;

    public bool HasEnded => Stage == UpdateStage.Ended;

    public bool IsRunning => Stage == UpdateStage.Running;

    public bool HasStatus => Stage != UpdateStage.Offered;

    public bool CanUpdate => Stage == UpdateStage.Offered || (HasEnded && !IsUpdated);

    public AlertLevel Level => IsUpdated ? AlertLevel.Calm : AlertLevel.Watch;

    public string Status => Texts.Current[Stage switch
    {
        UpdateStage.Waiting => "software.waiting",
        UpdateStage.Ended => Outcome switch
        {
            SoftwareOutcome.Updated => "software.updated",
            SoftwareOutcome.AfterRestart => "software.restart",
            SoftwareOutcome.Cancelled => "software.cancelled",
            SoftwareOutcome.InUse => "software.inuse",
            SoftwareOutcome.Busy => "software.busy",
            SoftwareOutcome.AsksForLicense => "software.license",
            SoftwareOutcome.NotGenuine => "software.notgenuine",
            SoftwareOutcome.NoSpace => "software.nospace",
            SoftwareOutcome.NoNetwork => "software.nonetwork",
            SoftwareOutcome.Blocked => "software.blocked",
            SoftwareOutcome.NotPossible => "software.notpossible",
            _ => "software.failed",
        },
        _ => "software.running",
    }];

    public void End(SoftwareOutcome outcome)
    {
        Outcome = outcome;
        Stage = UpdateStage.Ended;
    }

    public void Translate() => OnPropertyChanged(new PropertyChangedEventArgs(null));

    public override string ToString() => HasStatus ? $"{Name}, {Versions}, {Status}" : $"{Name}, {Versions}";
}

public sealed partial class SoftwareUpdatesViewModel : PageViewModel
{
    private readonly ISoftwareUpdates _updates;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private SoftwareSearch? _search;
    private bool _isStopping;

    public SoftwareUpdatesViewModel(ISoftwareUpdates updates, Func<DialogViewModel, Task<bool>> ask)
    {
        _updates = updates;
        _ask = ask;
        State = PageState.Empty;
    }

    [ObservableProperty]
    public partial IReadOnlyList<SoftwareUpdateRow> Rows { get; private set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand), nameof(UpdateCommand), nameof(UpdateAllCommand), nameof(StopCommand))]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial bool IsUpdating { get; private set; }

    public string ProgressText { get; private set; } = "";

    public bool HasSearched => _search is not null;

    public string Title => Text[_search switch
    {
        null => "software.title",
        { Result: SoftwareSearchResult.NoTool } => "software.notool.title",
        { Result: SoftwareSearchResult.Failed } => "software.search.failed.title",
        _ => "software.none.title",
    }];

    public string Message => Text[_search switch
    {
        null => "software.text",
        { Result: SoftwareSearchResult.NoTool } => "software.notool.text",
        { Result: SoftwareSearchResult.Failed } => "software.search.failed.text",
        _ => "software.none.text",
    }];

    public string SearchText => Text[HasSearched ? "software.search.again" : "software.search"];

    public bool HasUnreadable => _search?.Unreadable > 0;

    public string UnreadableText => Text.Format("software.unreadable", ("count", Format.Count(_search?.Unreadable ?? 0)));

    protected override void OnLanguageChanged()
    {
        foreach (var row in Rows)
        {
            row.Translate();
        }

        base.OnLanguageChanged();
    }

    private bool CanStart() => !IsUpdating;

    private bool CanUpdateAll() => !IsUpdating && Rows.Any(row => row.CanUpdate);

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task SearchAsync()
    {
        State = PageState.Loading;
        _search = await _updates.FindAsync();
        Rows = [.. _search.Updates.OrderBy(update => update.Name, StringComparer.CurrentCultureIgnoreCase).Select(update => new SoftwareUpdateRow(update))];
        State = Rows.Count > 0 ? PageState.Ready : PageState.Empty;
        OnPropertyChanged(new PropertyChangedEventArgs(null));
        UpdateAllCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task UpdateAsync(SoftwareUpdateRow row)
    {
        if (await _ask(new DialogViewModel(
            Text.Format("software.confirm.title", ("name", row.Name)), Text["software.confirm.text"], Text["software.update"], Text["dialog.cancel"])
        {
            Facts = [new(Text["software.confirm.old"], row.Update.Version), new(Text["software.confirm.new"], row.Update.NewVersion)],
        }))
        {
            await InstallAsync([row]);
        }
    }

    [RelayCommand(CanExecute = nameof(CanUpdateAll))]
    private async Task UpdateAllAsync()
    {
        var rows = Rows.Where(row => row.CanUpdate).ToArray();
        DialogChoice[] choices = [.. rows.Select(row => new DialogChoice(row.Name, row.Versions, null, isChecked: true))];
        if (await _ask(new DialogViewModel(
            Text["software.all.title"], Text["software.confirm.text"], Text["software.all.confirm"], Text["dialog.cancel"])
        {
            Choices = choices,
        }))
        {
            await InstallAsync([.. rows.Zip(choices).Where(pair => pair.Second.IsChecked).Select(pair => pair.First)]);
        }
    }

    [RelayCommand(CanExecute = nameof(IsUpdating))]
    private void Stop()
    {
        _isStopping = true;
        ProgressText = Text["software.stopping"];
        OnPropertyChanged(nameof(ProgressText));
    }

    private async Task InstallAsync(IReadOnlyList<SoftwareUpdateRow> rows)
    {
        if (IsUpdating)
        {
            return;
        }

        _isStopping = false;
        IsUpdating = true;
        foreach (var row in rows)
        {
            row.Stage = UpdateStage.Waiting;
        }

        foreach (var (index, row) in rows.Index())
        {
            if (_isStopping)
            {
                row.Stage = UpdateStage.Offered;
                continue;
            }

            ProgressText = Text.Format(
                "software.progress", ("number", Format.Count(index + 1)), ("count", Format.Count(rows.Count)), ("name", row.Name));
            OnPropertyChanged(nameof(ProgressText));
            row.Stage = UpdateStage.Running;
            row.End(await _updates.InstallAsync(row.Update));
        }

        IsUpdating = false;
    }
}
