using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Hardware;
using ShintView.Core.Languages;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Demo;

public sealed partial class DemoView : UserControl, IBrowser
{
    private static readonly Size SmallestLayout = new(1024, 688);
    private readonly DispatcherTimer _measures = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly AnalysisFile _analysis = new(Path.Combine(Path.GetTempPath(), "components.json"));
    private SampleAi _ai = new();
    private SamplePrograms _programs = new();
    private SampleState _pc = SamplePc.High;

    public DemoView()
    {
        InitializeComponent();
        Texts.Current.Use(Localizer.French);
        Restart();
        Pc.SelectionChanged += (_, _) => Restart();
        Ai.SelectionChanged += (_, _) => Restart();
        Language.Click += (_, _) => Texts.Current.Use(Texts.Current.Language == Localizer.French ? Localizer.English : Localizer.French);
        Look.Click += (_, _) => Application.Current!.RequestedThemeVariant =
            ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        _measures.Tick += (_, _) => Measure();
        _measures.Start();
    }

    private ShellViewModel Shell => (ShellViewModel)DataContext!;

    public async void Open(Uri page)
    {
        if (page.Host == "ollama.com" && page.AbsolutePath == "/download")
        {
            _ai.Search = SampleAi.OnlySoftware;
        }

        Tell($"Ici s'ouvre {page.Host}");
        await TopLevel.GetTopLevel(this)!.Launcher.LaunchUriAsync(page);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var scale = Math.Min(1, Math.Min(e.NewSize.Width / SmallestLayout.Width, e.NewSize.Height / SmallestLayout.Height));
        Scaler.LayoutTransform = scale is > 0 and < 1 ? new ScaleTransform(scale, scale) : null;
    }

    private void Restart()
    {
        var page = (DataContext as ShellViewModel)?.Navigation.TakeWhile(item => item != Shell.Current).Count() ?? 0;
        _ai = new SampleAi
        {
            Pace = TimeSpan.FromSeconds(1.5),
            AnswersNothing = Ai.SelectedIndex == 4,
            SearchOnceOpened = SampleAi.Several,
            Search = Ai.SelectedIndex switch
            {
                0 => SampleAi.Nothing,
                2 => SampleAi.Several,
                3 => SampleAi.Closed,
                _ => Pc.SelectedIndex == 0 ? SampleAi.Loaded : SampleAi.One,
            },
        };
        _programs = new SamplePrograms();
        _pc = Pc.SelectedIndex switch
        {
            0 => Ai.SelectedIndex is 1 or 2 or 4 ? SamplePc.WithAi : SamplePc.Calm,
            1 => SamplePc.High,
            2 => SamplePc.Critical,
            _ => SamplePc.Weak,
        };
        var shell = new ShellViewModel(
            new Preferences(new AppSettings { HasFinishedWelcome = true }),
            new AppServices(
                _programs,
                new SampleDiskActions { Pace = TimeSpan.FromSeconds(3) },
                new SampleSounds(),
                new SampleIcons(),
                new SampleUpdates(),
                new SampleHardware { Pace = TimeSpan.FromSeconds(0.3) },
                new AnalysisServices(_analysis, new SamplePages { WhenOpened = () => Tell("Ici s'ouvre la page de Windows") }))
            {
                Assistant = new AssistantServices(
                    _ai,
                    new SampleStartup { WhenOpened = () => Tell("Ici s'ouvrent les Paramètres de Windows") },
                    new SampleCards(),
                    new SampleBin { WhenOpened = () => Tell("Ici s'ouvre la Corbeille de Windows") },
                    this),
            });
        DataContext = shell;
        Measure();
        shell.Home.Show(SamplePc.PastOf(_pc));
        shell.Current = shell.Navigation[page];
    }

    private void Measure()
    {
        var programs = _pc.Programs.Where(program => !_programs.Asked.Contains(program.Id)).ToArray();
        Shell.Home.Show(_pc.Snapshot, _pc.Verdict, programs, SamplePc.LastHour(_pc));
        Shell.Programs.Show(programs);
    }

    private void Tell(string note)
    {
        Note.Text = note;
        DispatcherTimer.RunOnce(() => Note.Text = "", TimeSpan.FromSeconds(4));
    }
}
