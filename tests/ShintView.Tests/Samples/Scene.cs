using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.App.Views;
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
        SampleDiskActions? disk = null)
    {
        Texts.Current.Use(language);
        Application.Current!.RequestedThemeVariant = theme ?? ThemeVariant.Dark;
        State = state ?? SamplePc.High;
        Disk = disk ?? new SampleDiskActions();
        Shell = new ShellViewModel(
            new Preferences(new AppSettings { HasFinishedWelcome = !isFirstLaunch }),
            new AppServices(Programs, Disk, Sounds, new SampleIcons(), Updates, Hardware));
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

    public ShellViewModel Shell { get; }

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
        Settle();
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

    public void Dispose() => Window.Close();

    private void Measure()
    {
        Shell.Home.Show(State.Snapshot, State.Verdict, State.Programs, SamplePc.LastHour(State));
        Shell.Programs.Show(State.Programs);
    }
}
