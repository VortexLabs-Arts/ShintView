using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record InstalledRow(FoundItem Application, Bitmap? Picture, string Publisher, string Size, string Date, string UninstallLabel)
{
    public string Name => Application.Name;

    public string Initial => Name[..1];

    public override string ToString() => $"{Name}, {Publisher}, {Size}";
}

public sealed class InstalledSlot(string key, InstalledRow row) : Slot<InstalledRow>(key, row);

public sealed partial class InstalledViewModel(
    IDiskActions actions,
    DiskViewModel disk,
    ProgramPictures pictures,
    IWindowsPages pages,
    Func<DialogViewModel, Task<bool>> ask,
    TimeProvider? clock = null) : PageViewModel
{
    private const int LooksAfterUninstall = 20;
    private static readonly TimeSpan LookPace = TimeSpan.FromSeconds(3);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private IReadOnlyList<FoundItem> _applications = [];
    private int _reading;

    public ObservableCollection<InstalledSlot> Slots { get; } = [];

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameHeader), nameof(SizeHeader), nameof(DateHeader))]
    public partial DiskOrder Order { get; private set; } = new(DiskSort.Name, IsDescending: false);

    [ObservableProperty]
    public partial string NothingFound { get; private set; } = "";

    public SortHeader NameHeader => SortHeader.Of(Order, DiskSort.Name, "column.name", SortByCommand);

    public SortHeader SizeHeader => SortHeader.Of(Order, DiskSort.Size, "column.size", SortByCommand);

    public SortHeader DateHeader => SortHeader.Of(Order, DiskSort.Date, "column.installed", SortByCommand);

    public async Task LoadAsync()
    {
        var reading = ++_reading;
        try
        {
            var applications = await actions.FindApplicationsAsync();
            if (reading != _reading)
            {
                return;
            }

            _applications = applications;
            Refresh();
            await Task.Run(() => pictures.Prepare(applications.Select(application => application.Icon).OfType<string>()));
            Refresh();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceError("The installed applications were not read: {0}", error);
            State = PageState.Failed;
        }
    }

    protected override void OnLanguageChanged()
    {
        if (State is PageState.Ready or PageState.Empty)
        {
            Refresh();
        }

        base.OnLanguageChanged();
    }

    partial void OnSearchChanged(string value)
    {
        if (State is PageState.Ready or PageState.Empty)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var search = Search.Trim();
        var found = _applications.Where(application => application.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        Slots.Update(
            [.. Order.Of(found).Select(application => (application.ApplicationId!, Describe(application)))],
            (key, row) => new InstalledSlot(key, row));
        NothingFound = Text.Format("installed.empty", ("search", Search));
        State = found.Length > 0 ? PageState.Ready : PageState.Empty;
    }

    private InstalledRow Describe(FoundItem application) => new(
        application,
        application.Icon is { } icon ? pictures[icon] : null,
        application.Publisher ?? Text["sheet.publisher.unknown"],
        application.Size > 0 ? Format.Size(application.Size) : Text["disk.size.unknown"],
        application.Modified is { } date ? Format.Date(date) : "",
        Text.Format("installed.uninstall.named", ("name", application.Name)));

    [RelayCommand]
    private void SortBy(DiskSort sort)
    {
        Order = Order.Press(sort);
        Refresh();
    }

    // An uninstaller often removes its program from the list a moment after its window closes, or never shows a window.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task UninstallAsync(InstalledRow row)
    {
        if (!await disk.UninstallAsync(row.Application, ask))
        {
            return;
        }

        for (var look = 0; look < LooksAfterUninstall && _applications.Any(other => other.ApplicationId == row.Application.ApplicationId); look++)
        {
            await Task.Delay(LookPace, _clock);
            await LoadAsync();
        }
    }

    [RelayCommand]
    private void OpenWindowsSettings() => pages.Open(WindowsPage.Applications);
}
