using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Hardware;
using ShintView.Core.Past;
using ShintView.Core.Services;
using ShintView.Core.Settings;

namespace ShintView.Tests.Samples;

public sealed class Scene : IDisposable
{
    public Scene(
        ThemeVariant? theme = null,
        string language = "en",
        double width = 1280,
        double height = 800,
        SampleState? state = null,
        bool isFirstLaunch = false,
        bool isMeasured = true,
        SampleDiskActions? disk = null,
        TimeProvider? clock = null,
        bool suggestsAnAi = true,
        AnalysisFile? analysis = null)
    {
        Analysis = analysis ?? SampleAnalysis.NewFile();
        Texts.Current.Use(language);
        Application.Current!.RequestedThemeVariant = theme ?? ThemeVariant.Dark;
        State = state ?? SamplePc.High;
        Disk = disk ?? new SampleDiskActions();
        Ai.Suggestions = suggestsAnAi ? Ai.Suggestions : [];
        Shell = new ShellViewModel(
            new Preferences(new AppSettings { HasFinishedWelcome = !isFirstLaunch }),
            new AppServices(Programs, Disk, Sounds, new SampleIcons(), Updates, Hardware, new AnalysisServices(Analysis, Pages) { Clock = clock ?? TimeProvider.System })
            {
                Assistant = new AssistantServices(Ai, Startup, new SampleCards(), Bin, Browser) { Clock = clock ?? TimeProvider.System },
                Past = new PastServices(Inventory, ChangeFile, SlowdownFile) { Clock = clock ?? TimeProvider.System },
                Software = Software,
            });
        if (isMeasured)
        {
            Measure();
        }

        Window = new MainWindow { DataContext = Shell, Width = width, Height = height };
        Window.Show();
        Settle();
    }

    public SampleState State { get; }

    public SamplePrograms Programs { get; } = new();

    public SampleDiskActions Disk { get; }

    public SampleSounds Sounds { get; } = new();

    public SampleUpdates Updates { get; } = new();

    public SampleHardware Hardware { get; } = new();

    public AnalysisFile Analysis { get; }

    public SamplePages Pages { get; } = new();

    public SampleAi Ai { get; } = new();

    public SampleStartup Startup { get; } = new();

    public SampleBin Bin { get; } = new();

    public SampleBrowser Browser { get; } = new();

    public SampleSoftware Software { get; } = new();

    public SampleInventory Inventory { get; } = new();

    public PastFile<ChangeMemory> ChangeFile { get; } = SamplePast.NewFile(PastJson.Default.ChangeMemory);

    public PastFile<IReadOnlyList<Slowdown>> SlowdownFile { get; } = SamplePast.NewFile(PastJson.Default.IReadOnlyListSlowdown);

    public ShellViewModel Shell { get; }

    public AssistantViewModel Assistant => Shell.Assistant!;

    public MainWindow Window { get; }

    public static void Settle()
    {
        for (var turn = 0; turn < 4; turn++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    public void GoTo(PageViewModel page)
    {
        Shell.Current = Shell.Navigation.Single(item => item.Page == page);
        WaitFor(page is PastViewModel past ? past.LookAsync() : Task.CompletedTask);
    }

    public ComponentsViewModel AnalyzeComponents()
    {
        GoTo(Shell.Components);
        Shell.Components.AnalyzeCommand.Execute(null);
        Settle();
        return Shell.Components;
    }

    public WorkshopViewModel OpenWorkshop()
    {
        GoTo(Shell.Widget);
        Shell.Widget.CreateCommand.Execute(null);
        Settle();
        return Shell.Workshop!;
    }

    public void ScanDisk()
    {
        GoTo(Shell.Disk);
        Shell.Disk.AnalyzeCommand.Execute(null);
        Settle();
    }

    public PastViewModel OpenPast()
    {
        GoTo(Shell.Past!);
        return Shell.Past!;
    }

    public static void WaitFor(Task work)
    {
        while (!work.IsCompleted)
        {
            Settle();
            Thread.Sleep(1);
        }

        Settle();
    }

    public AssistantViewModel OpenAssistant(AiSearch? search = null)
    {
        Ai.Search = search ?? Ai.Search;
        GoTo(Assistant);
        return Assistant;
    }

    public AssistantViewModel Connect()
    {
        OpenAssistant(SampleAi.Loaded).ChooseAiCommand.Execute(null);
        Assistant.Choice.SearchAgainCommand.Execute(null);
        Settle();
        Assistant.Choice.ConnectCommand.Execute(null);
        Settle();
        return Assistant;
    }

    public void Ask(string question)
    {
        Assistant.Typed = question;
        Assistant.AskCommand.Execute(null);
        Settle();
    }

    public void Dispose() => Window.Close();

    private void Measure()
    {
        Shell.Home.Show(State.Snapshot, State.Verdict, State.Programs, SamplePc.LastHour(State));
        Shell.Home.Show(SamplePc.PastOf(State));
        Shell.Programs.Show(State.Programs);
    }
}
