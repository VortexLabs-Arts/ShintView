using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Past;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record ChangeRow(string? Day, string Icon, string Name, string What, string When)
{
    public bool StartsDay => Day is not null;

    public override string ToString() => string.Join(", ", new[] { Day, Name, What, When }.Where(text => !string.IsNullOrEmpty(text)));
}

public sealed record PastSlowdownRow(string? Day, AlertLevel Level, string LevelText, string Title, string Details, string? Before, string When)
{
    public bool StartsDay => Day is not null;

    public bool HasBefore => Before is not null;

    public override string ToString() =>
        string.Join(", ", new[] { Day, LevelText, Title, When, Details, Before }.Where(text => !string.IsNullOrEmpty(text)));
}

public sealed partial class PastViewModel(PastServices services, Func<DialogViewModel, Task<bool>> ask) : PageViewModel
{
    // An update may be dated before the restart that ends it, and only be announced as done after it.
    private static readonly TimeSpan LateUpdates = TimeSpan.FromDays(2);

    private const int NamedChanges = 3;
    private const double NearlyAll = 0.75;
    private const double Half = 0.5;

    private ChangeMemory? _memory;
    private Task? _look;
    private Task? _loading;
    private Task _saving = Task.CompletedTask;

    public SlowdownRecorder Recorder { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsChanges), nameof(ShowsSlowdowns))]
    public partial int TabIndex { get; set; }

    public bool ShowsChanges => TabIndex == 0;

    public bool ShowsSlowdowns => !ShowsChanges;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSlowdowns), nameof(HasAnything))]
    public partial IReadOnlyList<PastSlowdownRow> Slowdowns { get; private set; } = [];

    public bool HasSlowdowns => Slowdowns.Count > 0;

    public bool HasAnything => HasChanges || HasSlowdowns;

    [ObservableProperty]
    public partial IReadOnlyList<ChangeRow> Changes { get; private set; } = [];

    [ObservableProperty]
    public partial bool CannotSave { get; private set; }

    public string KeptText => Text.Format("past.kept", ("days", Format.Count(ChangeFinder.KeptDays)));

    public bool HasChanges => _memory?.Changes.Count > 0;

    private DateTime Now => services.Clock.GetLocalNow().LocalDateTime;

    public Task LookAsync() => _look is { IsCompleted: false } ? _look : _look = ReadAsync();

    protected override void OnLanguageChanged()
    {
        Show();
        base.OnLanguageChanged();
    }

    /// <summary>Called when a slowdown starts or ends. The file is read first, so that it is never replaced by a shorter one.</summary>
    public async Task KeepSlowdownsAsync()
    {
        await (_loading ??= LoadSlowdownsAsync());
        await SaveSlowdownsAsync();
        ShowSlowdowns();
    }

    private async Task LoadSlowdownsAsync() => Recorder.Restore(await Task.Run(services.Slowdowns.Load) ?? [], Now);

    private async Task SaveSlowdownsAsync()
    {
        var history = Recorder.History;
        await (_saving = SaveAfterAsync(_saving));

        async Task SaveAfterAsync(Task previous)
        {
            await previous;
            CannotSave = !await Task.Run(() => services.Slowdowns.Save(history));
        }
    }

    private async Task ReadAsync()
    {
        await (_loading ??= LoadSlowdownsAsync());
        ShowSlowdowns();
        _memory ??= await Task.Run(services.Changes.Load);
        var inventory = await services.Inventory.ReadAsync();
        var updates = await services.Inventory.FindUpdatesAsync(
            _memory is null ? Now.Date.AddDays(-ChangeFinder.KeptDays) : _memory.SeenAt - LateUpdates);
        await KeepAsync(past => ChangeFinder.Look(past, inventory, updates, Now));
    }

    private async Task KeepAsync(Func<ChangeMemory?, ChangeMemory> change)
    {
        var past = _memory;
        (_memory, CannotSave) = await Task.Run(() =>
        {
            var memory = change(past);
            return (memory, !services.Changes.Save(memory));
        });
        Show();
    }

    private void Show()
    {
        if (_memory is null)
        {
            return;
        }

        DateTime? day = null;
        Changes = [.. _memory.Changes.Select(change =>
        {
            var startsDay = change.Time.Date != day;
            day = change.Time.Date;
            return Describe(change, startsDay ? Format.Day(change.Time, Now) : null);
        })];
        State = HasChanges ? PageState.Ready : PageState.Empty;
        OnPropertyChanged(nameof(HasChanges));
        ShowSlowdowns();
    }

    private void ShowSlowdowns()
    {
        DateTime? day = null;
        Slowdowns = [.. Recorder.History.OrderByDescending(slowdown => slowdown.Start).Select(slowdown =>
        {
            var startsDay = slowdown.Start.Date != day;
            day = slowdown.Start.Date;
            return Describe(slowdown, startsDay ? Format.Day(slowdown.Start, Now) : null);
        })];
        OnPropertyChanged(nameof(HasAnything));
    }

    private PastSlowdownRow Describe(Slowdown slowdown, string? day)
    {
        var title = (slowdown.Cause, slowdown.TopShare) switch
        {
            (Measure.Processor, >= NearlyAll) => "past.processor.most",
            (Measure.Processor, >= Half) => "past.processor.half",
            (Measure.Processor, _) => "past.processor.many",
            (_, >= NearlyAll) => "past.memory.most",
            (_, >= Half) => "past.memory.half",
            _ => "past.memory.many",
        };
        var duration = Format.Minutes(Math.Max(1, (int)slowdown.Duration.TotalMinutes));
        var before = ChangeFinder.JustBefore(_memory?.Changes ?? [], slowdown.Start).Select(change => change.Name).Distinct().ToArray();
        return new PastSlowdownRow(
            day,
            slowdown.Level,
            Text[MeasureViewModel.LevelKey(slowdown.Level)],
            slowdown.TopShare >= Half && slowdown.Programs.Count > 0 ? Text.Format(title, ("program", slowdown.Programs[0])) : Text[title],
            string.Join(" ", new[]
            {
                Text.Format(slowdown.IsOngoing ? "past.lasts" : "past.lasted", ("duration", duration)),
                slowdown.Programs.Count > 0
                    ? Text.Format("past.programs", ("programs", string.Join(", ", slowdown.Programs))) : Text["past.programs.unknown"],
            }),
            before.Length == 0 ? null : before.Length <= NamedChanges
                ? Text.Format("past.before", ("names", string.Join(", ", before)))
                : Text.Format("past.before.more", ("names", string.Join(", ", before.Take(NamedChanges))), ("count", Format.Count(before.Length - NamedChanges))),
            Format.Hour(slowdown.Start));
    }

    private static ChangeRow Describe(PcChange change, string? day)
    {
        var (icon, key) = change.Kind switch
        {
            ChangeKind.Application => ("Icon.Programs", change.Action switch
            {
                ChangeAction.Added => "past.application.added",
                ChangeAction.Updated => "past.application.updated",
                ChangeAction.Removed => "past.application.removed",
                _ => "past.application.dated",
            }),
            ChangeKind.Driver => ("Icon.Processor", change.Action switch
            {
                ChangeAction.Updated => "past.driver.updated",
                ChangeAction.Removed => "past.driver.removed",
                ChangeAction.Added => "past.driver.added",
                _ => "past.driver.windows",
            }),
            ChangeKind.Startup => ("Icon.Start", "past.startup"),
            _ => ("Icon.Windows", "past.update"),
        };
        var what = (change.OldVersion, change.NewVersion) switch
        {
            ({ } old, { } version) when old != version => Text.Format("past.versions", ("what", Text[key]), ("old", old), ("new", version)),
            (_, { } version) => Text.Format("past.version", ("what", Text[key]), ("version", version)),
            _ => Text[key],
        };
        return new ChangeRow(day, icon, change.Name, what, change switch
        {
            { IsDayOnly: true } => "",
            { NotBefore: { } date } => Text.Format("past.since", ("date", Format.Date(date))),
            { Kind: ChangeKind.WindowsUpdate } or { Kind: ChangeKind.Driver, Action: ChangeAction.AddedOrUpdated } => Format.Hour(change.Time),
            _ => Text.Format("past.seen", ("time", Format.Hour(change.Time))),
        });
    }

    [RelayCommand]
    private async Task EraseAsync()
    {
        if (!await ask(new DialogViewModel(
            Text["past.erase.title"], Text["past.erase.text"], Text["past.erase"], Text["dialog.cancel"])))
        {
            return;
        }

        await (_look ?? Task.CompletedTask);
        Recorder.Erase(Now);
        await SaveSlowdownsAsync();
        await (_look = KeepAsync(past => ChangeFinder.Erase(past!, Now)));
    }
}
