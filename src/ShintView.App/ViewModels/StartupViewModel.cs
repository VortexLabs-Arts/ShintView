using System.Diagnostics;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record StartupRow(StartupEntry Entry, Bitmap? Picture, string Origin, string State, string Action, string ActionLabel, string SettingsLabel, string SheetLabel)
{
    public string Initial => Entry.Name[..1];

    public bool CanChange => !Entry.IsManagedByWindows;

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
            Text["dialog.cancel"]) { Facts = FactsOf(entry) }))
        {
            return false;
        }

        if (!isWanted && !await confirm(new DialogViewModel(
            Text.Format("startup.stop.title", ("program", entry.Name)),
            Text.Format("startup.stop.text", ("program", entry.Name)),
            Text["startup.stop"],
            Text["dialog.cancel"]) { Facts = FactsOf(entry), Warning = CautionOf(entry.Caution) ?? warning }))
        {
            return false;
        }

        try
        {
            await programs.ChangeAsync(entry, isWanted);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceWarning("Windows did not change the startup of {0}: {1}", entry.Name, error.Message);
        }

        var seen = (await LoadAsync()).FirstOrDefault(other => other.Id == entry.Id);
        if (seen?.IsEnabled == isWanted)
        {
            remember(new AcceptedAction(DateTime.Now, isWanted ? AcceptedKind.StartupOn : AcceptedKind.StartupOff, entry.Name));
            return true;
        }

        var isRefused = !IsFailed && seen is not null;
        await ask(new DialogViewModel(
            Text[isRefused ? "startup.refused.title" : "startup.unsure.title"],
            Text[isRefused ? "startup.refused.text" : "startup.unsure.text"],
            Text["dialog.understood"]));
        return false;
    }

    private static DialogFact[] FactsOf(StartupEntry entry) =>
    [
        new(Text["sheet.publisher"], entry.Publisher ?? Text["sheet.publisher.unknown"]),
        .. entry.ProgramId?.LastIndexOf('\\') is > 0 and var end ? (DialogFact[])[new(Text["sheet.location"], entry.ProgramId[..end])] : [],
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
            Text.Format("startup.sheet", ("program", entry.Name)))),
    ];

    [RelayCommand]
    private Task<bool> ChangeAsync(StartupRow row) => ChangeAsync(row.Entry, ask, confirmsEverything: false);

    [RelayCommand]
    private void OpenSheet(StartupRow row) => openSheet(row.Entry);

    [RelayCommand]
    private void OpenWindowsSettings() => programs.OpenWindowsSettings();
}
