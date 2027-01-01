using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Past;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record ChangeRow(string? Day, string Icon, string Name, string What, string When)
{
    public bool StartsDay => Day is not null;

    public override string ToString() => string.Join(", ", new[] { Day, Name, What, When }.Where(text => !string.IsNullOrEmpty(text)));
}

public sealed partial class PastViewModel(PastServices services, Func<DialogViewModel, Task<bool>> ask) : PageViewModel
{
    // An update may be dated before the restart that ends it, and only be announced as done after it.
    private static readonly TimeSpan LateUpdates = TimeSpan.FromDays(2);

    private ChangeMemory? _memory;
    private Task? _look;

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

    private async Task ReadAsync()
    {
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
                _ => "past.driver.added",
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
            { Kind: ChangeKind.WindowsUpdate } => Format.Hour(change.Time),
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
        await (_look = KeepAsync(past => ChangeFinder.Erase(past!, Now)));
    }
}
