using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Measures;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record NavigationItem(string Icon, LiveText Text, PageViewModel Page)
{
    public override string ToString() => Text.Value;
}

public sealed partial class ShellViewModel : ObservableObject
{
    private Task _previousDialog = Task.CompletedTask;

    public ShellViewModel(Preferences preferences, AppServices services)
    {
        Preferences = preferences;
        Pictures = new ProgramPictures(services.Icons);
        Home = new HomeViewModel(preferences, Pictures, GoTo);
        Programs = new ProgramsViewModel(services.Programs, Pictures, AskAsync);
        Disk = new DiskViewModel(services.Disk, AskAsync);
        Widget = new WidgetEditorViewModel(preferences);
        Settings = new SettingsViewModel(preferences, services.Sounds);
        Update = new UpdateViewModel(preferences, services.Updates);
        Navigation =
        [
            new("Icon.Home", new LiveText("nav.home"), Home),
            new("Icon.Programs", new LiveText("nav.programs"), Programs),
            new("Icon.Disk", new LiveText("nav.disk"), Disk),
            new("Icon.Widget", new LiveText("nav.widget"), Widget),
            new("Icon.Settings", new LiveText("nav.settings"), Settings),
        ];
        Current = Navigation[0];
        if (!preferences.HasFinishedWelcome)
        {
            Welcome = new WelcomeViewModel(preferences, () => Welcome = null);
        }
    }

    public Preferences Preferences { get; }

    public ProgramPictures Pictures { get; }

    public HomeViewModel Home { get; }

    public ProgramsViewModel Programs { get; }

    public DiskViewModel Disk { get; }

    public WidgetEditorViewModel Widget { get; }

    public SettingsViewModel Settings { get; }

    public UpdateViewModel Update { get; }

    public IReadOnlyList<NavigationItem> Navigation { get; }

    [ObservableProperty]
    public partial NavigationItem Current { get; set; }

    [ObservableProperty]
    public partial WelcomeViewModel? Welcome { get; set; }

    [ObservableProperty]
    public partial DialogViewModel? Dialog { get; set; }

    public Task<bool> AskAsync(DialogViewModel dialog)
    {
        var answer = AskAfterAsync(_previousDialog, dialog);
        _previousDialog = answer;
        return answer;
    }

    private async Task<bool> AskAfterAsync(Task previous, DialogViewModel dialog)
    {
        await previous;
        Dialog = dialog;
        try
        {
            return await dialog.Answer;
        }
        finally
        {
            Dialog = null;
        }
    }

    partial void OnCurrentChanged(NavigationItem value)
    {
        if (value.Page == Disk)
        {
            _ = Disk.RefreshDrivesAsync();
        }
    }

    private void GoTo(Measure? cause) => Current = Navigation[cause == Measure.Disk ? 2 : 1];
}
