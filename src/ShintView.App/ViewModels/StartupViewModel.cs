using System.Diagnostics;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record StartupRow(StartupEntry Entry, Bitmap? Picture, string Origin, string State, string Action, string ActionLabel, string SettingsLabel, string SheetLabel, string RemoveLabel)
{
    public string Initial => Entry.Name[..1];

    public bool CanChange => !Entry.IsManagedByWindows;

    public bool CanRemove => Entry.IsAddedByShintView;

    public override string ToString() => $"{Entry.Name}, {State}";
}

public sealed partial class StartupViewModel(
    IStartupPrograms programs,
    ProgramPictures pictures,
    Func<DialogViewModel, Task<bool>> ask,
    Action<AcceptedAction> remember,
    Action<StartupEntry> openSheet) : PageViewModel
{
    private IReadOnlyList<StartupEntry> _entries = [];
    private int _reading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TabText))]
    public partial IReadOnlyList<StartupRow> Rows { get; private set; } = [];

    public string TabText => IsLoading || IsFailed
        ? Text["programs.tab.startup"]
        : Text.Format("programs.tab.startup.count", ("count", Format.Count(Rows.Count)));

    public async Task<IReadOnlyList<StartupEntry>> LoadAsync()
    {
        var reading = ++_reading;
        try
        {
            var entries = await ReadAsync();
            if (reading != _reading)
            {
                return entries;
            }

            State = entries.Count > 0 ? PageState.Ready : PageState.Empty;
            if (!entries.SequenceEqual(_entries))
            {
                _entries = entries;
                Refresh();
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceError("The startup programs were not read: {0}", error);
            _entries = [];
            State = PageState.Failed;
        }

        OnPropertyChanged(nameof(TabText));
        return _entries;
    }

    private async Task<IReadOnlyList<StartupEntry>> ReadAsync()
    {
        var entries = await programs.FindAsync().ConfigureAwait(false);
        pictures.Prepare(entries.Select(entry => entry.ProgramId).OfType<string>());
        return entries;
    }

    public async Task<bool> ChangeAsync(StartupEntry entry, Func<DialogViewModel, Task<bool>> confirm, bool confirmsEverything, string? warning = null)
    {
        var isWanted = !entry.IsEnabled;
        if (isWanted && confirmsEverything && !await confirm(new DialogViewModel(
            Text.Format("startup.start.title", ("program", entry.Name)),
            Text.Format("startup.start.text", ("program", entry.Name)),
            Text["startup.start"],
            Text["dialog.cancel"]) { Facts = FactsOf(entry.Publisher, entry.ProgramId) }))
        {
            return false;
        }

        if (!isWanted && !await confirm(new DialogViewModel(
            Text.Format("startup.stop.title", ("program", entry.Name)),
            Text.Format("startup.stop.text", ("program", entry.Name)),
            Text["startup.stop"],
            Text["dialog.cancel"]) { Facts = FactsOf(entry.Publisher, entry.ProgramId), Warning = CautionOf(entry.Caution) ?? warning }))
        {
            return false;
        }

        await AttemptAsync(entry.Name, () => programs.ChangeAsync(entry, isWanted));
        var seen = (await LoadAsync()).FirstOrDefault(other => other.Id == entry.Id);
        if (seen?.IsEnabled == isWanted)
        {
            remember(new AcceptedAction(DateTime.Now, isWanted ? AcceptedKind.StartupOn : AcceptedKind.StartupOff, entry.Name));
            return true;
        }

        await ExplainFailureAsync(isRefused: !IsFailed && seen is not null, "startup.refused.text");
        return false;
    }

    private static async Task AttemptAsync(string name, Func<Task> change)
    {
        try
        {
            await change();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceWarning("Windows did not change the startup of {0}: {1}", name, error.Message);
        }
    }

    private Task<bool> ExplainFailureAsync(bool isRefused, string refusal) => TellAsync(
        Text[isRefused ? "startup.refused.title" : "startup.unsure.title"], Text[isRefused ? refusal : "startup.unsure.text"]);

    private Task<bool> TellAsync(string title, string text) => ask(new DialogViewModel(title, text, Text["dialog.understood"]));

    private static DialogFact[] FactsOf(string? publisher, string? programId) =>
    [
        new(Text["sheet.publisher"], publisher ?? Text["sheet.publisher.unknown"]),
        .. programId?.LastIndexOf('\\') is > 0 and var end ? (DialogFact[])[new(Text["sheet.location"], programId[..end])] : [],
    ];

    protected override void OnLanguageChanged()
    {
        Refresh();
        base.OnLanguageChanged();
    }

    public static string StateOf(StartupEntry entry) => Text[entry.IsEnabled ? "startup.on" : "startup.off"];

    private static string? CautionOf(StartupCaution caution) => caution switch
    {
        StartupCaution.Security => Text["startup.caution.security"],
        StartupCaution.Vpn => Text["startup.caution.vpn"],
        StartupCaution.Sound => Text["startup.caution.sound"],
        StartupCaution.Device => Text["startup.caution.device"],
        StartupCaution.Sync => Text["startup.caution.sync"],
        _ => null,
    };

    private static string OriginOf(StartupEntry entry)
    {
        var publisher = entry.Publisher ?? Text["sheet.publisher.unknown"];
        return entry.IsManagedByWindows ? Text.Format("startup.everyone", ("publisher", publisher)) : publisher;
    }

    private void Refresh() => Rows =
    [
        .. _entries.OrderByDescending(entry => entry.IsEnabled).ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).Select(entry => new StartupRow(
            entry,
            entry.ProgramId is { } id ? pictures[id] : null,
            OriginOf(entry),
            StateOf(entry),
            Text[entry.IsEnabled ? "startup.stop" : "startup.start"],
            Text.Format(entry.IsEnabled ? "startup.stop.named" : "startup.start.named", ("program", entry.Name)),
            Text.Format("startup.settings.named", ("program", entry.Name)),
            Text.Format("startup.sheet", ("program", entry.Name)),
            Text.Format("startup.remove.named", ("program", entry.Name)))),
    ];

    [RelayCommand]
    private Task<bool> ChangeAsync(StartupRow row) => ChangeAsync(row.Entry, ask, confirmsEverything: false);

    [RelayCommand]
    private async Task AddAsync()
    {
        var picker = new ApplicationPicker(programs, pictures);
        _ = picker.LoadAsync();
        if (!await ask(new DialogViewModel(
            Text["startup.add.title"], Text["startup.add.text"], Text["startup.add.choose"], Text["dialog.cancel"]) { Picker = picker })
            || picker.Selected?.Application is not { } application)
        {
            return;
        }

        if (application.NeedsAdministrator)
        {
            await TellAsync(
                Text.Format("startup.admin.title", ("program", application.Name)), Text.Format("startup.admin.text", ("program", application.Name)));
            return;
        }

        if (!await ask(new DialogViewModel(
            Text.Format("startup.add.confirm.title", ("program", application.Name)),
            Text.Format("startup.add.confirm.text", ("program", application.Name)),
            Text["startup.add.confirm"],
            Text["dialog.cancel"]) { Facts = FactsOf(application.Publisher, application.ProgramId) }))
        {
            return;
        }

        await AttemptAsync(application.Name, () => programs.AddAsync(application));
        var seen = (await LoadAsync()).FirstOrDefault(entry => string.Equals(entry.ProgramId, application.ProgramId, StringComparison.OrdinalIgnoreCase));
        if (seen is { IsEnabled: true })
        {
            remember(new AcceptedAction(DateTime.Now, AcceptedKind.StartupAdded, seen.Name));
            return;
        }

        await ExplainFailureAsync(isRefused: !IsFailed && seen is null, "startup.refused.again");
    }

    [RelayCommand]
    private async Task RemoveAsync(StartupRow row)
    {
        var entry = row.Entry;
        if (!await ask(new DialogViewModel(
            Text.Format("startup.remove.title", ("program", entry.Name)),
            Text.Format("startup.remove.text", ("program", entry.Name)),
            Text["startup.remove"],
            Text["dialog.cancel"])))
        {
            return;
        }

        var result = RecycleResult.Refused;
        await AttemptAsync(entry.Name, async () => result = await programs.RemoveAsync(entry));
        var isGone = (await LoadAsync()).All(other => other.Id != entry.Id) && !IsFailed;
        if (isGone)
        {
            remember(new AcceptedAction(DateTime.Now, AcceptedKind.StartupOff, entry.Name));
        }
        else if (result == RecycleResult.Changed)
        {
            await TellAsync(Text["startup.changed.title"], Text["startup.changed.text"]);
        }
        else
        {
            await ExplainFailureAsync(isRefused: !IsFailed, "startup.refused.again");
        }
    }

    [RelayCommand]
    private void OpenSheet(StartupRow row) => openSheet(row.Entry);

    [RelayCommand]
    private void OpenWindowsSettings() => programs.OpenWindowsSettings();
}
