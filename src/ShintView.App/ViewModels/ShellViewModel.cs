using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record NavigationItem(string Icon, LiveText Text, PageViewModel Page)
{
    public override string ToString() => Text.Value;
}

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IHardware _hardware;
    private Task _previousDialog = Task.CompletedTask;

    public ShellViewModel(Preferences preferences, AppServices services)
    {
        Preferences = preferences;
        _hardware = services.Hardware;
        Pictures = new ProgramPictures(services.Icons);
        Home = new HomeViewModel(preferences, Pictures, GoTo, services.Assistant is null ? null : new HomeExtras(
            new RelayCommand(() => GoTo(Assistant)),
            new AsyncRelayCommand(ExplainAsync),
            new RelayCommand<string>(OpenSheet),
            new AsyncRelayCommand(ShowDiagnosisAsync),
            services.Past is null ? null : new RelayCommand(OpenSlowdowns)));
        Disk = new DiskViewModel(services.Disk, AskAsync, bin: services.Assistant?.Bin, preferences: preferences) 
        {
            Running = () => Programs!.Running,
            ShowInstalled = OpenInstalled,
        };
        Programs = new ProgramsViewModel(
            services.Programs,
            Pictures,
            AskAsync,
            services.Assistant,
            Journal.Add,
            new InstalledViewModel(services.Disk, Disk, Pictures, services.Analysis.Pages, AskAsync, services.Assistant?.Clock),
            services.Software);
        Components = new ComponentsViewModel(services.Hardware, services.Analysis, preferences);
        Past = services.Past is null ? null : new PastViewModel(services.Past, AskAsync);
        Widget = new WidgetEditorViewModel(preferences, OpenWorkshop);
        Settings = new SettingsViewModel(preferences, services.Sounds);
        Update = new UpdateViewModel(preferences, services.Updates);
        Assistant = services.Assistant is null ? null : new AssistantViewModel(
            services.Assistant,
            Disk,
            Programs,
            Pictures,
            preferences,
            AskAsync,
            new AssistantDoors(
                () => Home.Reading,
                () => new PastReading(Home.SlowdownCount, Home.Slowdowns, Home.PastText),
                OpenDisk,
                () => OpenPrograms(0),
                () => OpenPrograms(1),
                () => OpenPrograms(2),
                OpenSheet,
                Components,
                OpenComponents,
                Past,
                OpenChanges,
                () => OpenPrograms(3),
                ReadGraphicsMemoryAsync),
            Journal);
        Navigation =
        [
            new("Icon.Home", new LiveText("nav.home"), Home),
            .. Assistant is null ? (NavigationItem[])[] : [new("Icon.Ask", new LiveText("nav.assistant"), Assistant)],
            new("Icon.Programs", new LiveText("nav.programs"), Programs),
            new("Icon.Disk", new LiveText("nav.disk"), Disk),
            new("Icon.Processor", new LiveText("nav.components"), Components),
            .. Past is null ? (NavigationItem[])[] : [new("Icon.Clock", new LiveText("nav.past"), Past)],
            new("Icon.Widget", new LiveText("nav.widget"), Widget),
            new("Icon.Settings", new LiveText("nav.settings"), Settings),
        ];
        Programs.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(ProgramsViewModel.Sheet))
            {
                OnPropertyChanged(nameof(IsMainFree));
            }
        };
        Current = Navigation[0];
        if (!preferences.HasFinishedWelcome)
        {
            Welcome = new WelcomeViewModel(preferences, () => Welcome = null);
        }
    }

    public Preferences Preferences { get; }

    public ObservableCollection<AcceptedAction> Journal { get; } = [];

    public ProgramPictures Pictures { get; }

    public HomeViewModel Home { get; }

    public AssistantViewModel? Assistant { get; }

    public ProgramsViewModel Programs { get; }

    public DiskViewModel Disk { get; }

    public ComponentsViewModel Components { get; }

    public PastViewModel? Past { get; }

    public WidgetEditorViewModel Widget { get; }

    public SettingsViewModel Settings { get; }

    public UpdateViewModel Update { get; }

    public IReadOnlyList<NavigationItem> Navigation { get; }

    [ObservableProperty]
    public partial NavigationItem Current { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMainShown))]
    public partial WelcomeViewModel? Welcome { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMainShown))]
    public partial WorkshopViewModel? Workshop { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMainFree), nameof(IsSheetFree))]
    public partial DialogViewModel? Dialog { get; set; }

    public bool IsMainFree => IsSheetFree && Programs.Sheet is null;

    public bool IsSheetFree => Dialog is null;

    public bool IsMainShown => Welcome is null && Workshop is null;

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
        Assistant?.IsShown = value.Page == Assistant;
        if (value.Page == Disk)
        {
            _ = Disk.RefreshPlaceAsync();
        }
        else if (value.Page == Programs)
        {
            _ = Programs.RefreshAsync();
        }
        else if (value.Page == Components)
        {
            Components.Open();
        }
        else if (value.Page == Past)
        {
            _ = Past?.LookAsync();
        }
        else if (value.Page == Assistant)
        {
            _ = Assistant?.OpenAsync();
        }
    }

    public void OpenComponents()
    {
        Workshop?.LeaveCommand.Execute(null);
        Programs.Sheet?.CloseCommand.Execute(null);
        GoTo(Components);
    }

    private void OpenWorkshop(WidgetStyle? edited) =>
        Workshop = new WorkshopViewModel(Preferences, AskAsync, () => Workshop = null, edited);

    private void GoTo(PageViewModel? page) => Current = Navigation.FirstOrDefault(item => item.Page == page) ?? Current;

    private void GoTo(Measure? cause) => GoTo(cause == Measure.Disk ? Disk : Programs);

    private void OpenDisk(DiskFilter filter)
    {
        GoTo(Disk);
        Disk.FilterIndex = (int)filter;
    }

    private void OpenPrograms(int tab)
    {
        GoTo(Programs);
        Programs.TabIndex = tab;
    }

    // Without an answer, the PC is judged as if it had no graphics card: a lighter AI is advised.
    private async Task<long> ReadGraphicsMemoryAsync() => await DiagnosisReport.ReadAsync(_hardware, PartKind.Graphics) is GraphicsPart graphics
        ? graphics.Cards.Where(card => card.IsDedicated == true).Max(card => card.Memory) ?? 0
        : 0;

    private void OpenChanges()
    {
        GoTo(Past);
        Past?.TabIndex = 0;
    }

    private void OpenSlowdowns()
    {
        GoTo(Past);
        Past?.TabIndex = 1;
    }

    private void OpenInstalled(string application)
    {
        OpenPrograms(2);
        Programs.Search = application;
    }

    private void OpenSheet(string? programId)
    {
        if (programId is not null)
        {
            _ = Programs.OpenSheetAsync(programId);
        }
    }

    private Task ExplainAsync()
    {
        GoTo(Assistant);
        return Assistant?.AskReadyAsync(AssistantTopic.Slowness) ?? Task.CompletedTask;
    }

    private async Task ShowDiagnosisAsync()
    {
        if (Home.Reading is { } reading)
        {
            await AskAsync(new DialogViewModel(
                Texts.Current["report.title"], Texts.Current["report.text"], Texts.Current["report.copy"], Texts.Current["dialog.close.short"])
            {
                Excerpt = await DiagnosisReport.WriteAsync(reading, _hardware, Components.Analysis),
            });
        }
    }
}
