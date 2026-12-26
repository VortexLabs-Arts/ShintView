using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record StartupRow(StartupEntry Entry, Bitmap? Picture, string State, string Action, string ActionLabel)
{
    public string Initial => Entry.Name[..1];

    public string Publisher => Entry.Publisher ?? Texts.Current["sheet.publisher.unknown"];

    public bool CanChange => !Entry.IsManagedByWindows;

    public override string ToString() => $"{Entry.Name}, {State}";
}

public sealed partial class StartupViewModel(
    IStartupPrograms programs,
    ProgramPictures pictures,
    Func<DialogViewModel, Task<bool>> ask,
    Action<AcceptedAction> remember) : PageViewModel
{
    private IReadOnlyList<StartupEntry> _entries = [];

    [ObservableProperty]
    public partial IReadOnlyList<StartupRow> Rows { get; private set; } = [];

    public async Task<IReadOnlyList<StartupEntry>> LoadAsync()
    {
        try
        {
            _entries = await programs.FindAsync();
            Refresh();
            State = _entries.Count > 0 ? PageState.Ready : PageState.Empty;
        }
        catch (IOException)
        {
            State = PageState.Failed;
        }

        return _entries;
    }

    protected override void OnLanguageChanged()
    {
        Refresh();
        base.OnLanguageChanged();
    }

    public static string StateOf(StartupEntry entry) => Text[entry.IsEnabled ? "startup.on" : "startup.off"];

    private static string? CautionOf(StartupCaution caution) => caution switch
    {
        StartupCaution.Security => Text["startup.caution.security"],
        StartupCaution.Sound => Text["startup.caution.sound"],
        StartupCaution.Device => Text["startup.caution.device"],
        StartupCaution.Sync => Text["startup.caution.sync"],
        _ => null,
    };

    private void Refresh() => Rows =
    [
        .. _entries.Select(entry => new StartupRow(
            entry,
            entry.ProgramId is { } id ? pictures[id] : null,
            StateOf(entry),
            Text[entry.IsEnabled ? "startup.stop" : "startup.start"],
            Text.Format(entry.IsEnabled ? "startup.stop.named" : "startup.start.named", ("program", entry.Name)))),
    ];

    [RelayCommand]
    private async Task ChangeAsync(StartupRow row)
    {
        var entry = row.Entry;
        if (entry.IsEnabled && !await ask(new DialogViewModel(
            Text.Format("startup.stop.title", ("program", entry.Name)),
            Text.Format("startup.stop.text", ("program", entry.Name)),
            Text["startup.stop"],
            Text["dialog.cancel"]) { Warning = CautionOf(entry.Caution) }))
        {
            return;
        }

        if (await programs.ChangeAsync(entry, !entry.IsEnabled))
        {
            remember(new AcceptedAction(
                DateTime.Now, entry.IsEnabled ? AcceptedKind.StartupOff : AcceptedKind.StartupOn, entry.Name));
        }
        else
        {
            await ask(new DialogViewModel(
                Text["startup.refused.title"], Text["startup.refused.text"], Text["dialog.understood"]));
        }

        await LoadAsync();
    }

    [RelayCommand]
    private void OpenWindowsSettings() => programs.OpenWindowsSettings();
}
