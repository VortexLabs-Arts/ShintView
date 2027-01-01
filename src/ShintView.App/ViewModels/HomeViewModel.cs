using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record ProgramLine(string Id, string Name, string Initial, Bitmap? Picture, string Processor, string Memory, string Disk);

public sealed class ProgramLineSlot(string key, ProgramLine line) : Slot<ProgramLine>(key, line);

public sealed class MeasureSlot(string key, MeasureViewModel measure) : Slot<MeasureViewModel>(key, measure);

public sealed record SlowdownRow(AlertLevel Level, string LevelText, string Title, string Programs)
{
    public override string ToString() => $"{Title}, {Programs}";
}

public sealed record HomeExtras(ICommand Ask, ICommand Explain, ICommand OpenSheet, ICommand CopyDiagnosis, ICommand? OpenPast);

public sealed partial class HomeViewModel : PageViewModel
{
    private const int ShownSlowdowns = 3;

    private const int GreediestCount = 5;

    private readonly ProgramPictures _pictures;
    private readonly Action<Measure?> _goTo;
    private SystemSnapshot? _snapshot;
    private Verdict _verdict = Verdict.Fine;
    private IReadOnlyList<ProgramUsage> _programs = [];
    private IReadOnlyList<SystemSnapshot> _history = [];
    private RecentPast? _past;

    public HomeViewModel(
        Preferences preferences, ProgramPictures pictures, Action<Measure?> goTo, HomeExtras? extras = null)
    {
        Extras = extras;
        _pictures = pictures;
        _goTo = goTo;
        History = new HistoryViewModel(preferences);
        preferences.PropertyChanged += (_, _) => Refresh();
    }

    public HistoryViewModel History { get; }

    public HomeExtras? Extras { get; }

    public bool HasExtras => Extras is not null;

    public PcReading? Reading => _snapshot is { } snapshot ? new PcReading(snapshot, _verdict, _programs) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSlowdowns), nameof(HasNoSlowdown))]
    public partial IReadOnlyList<SlowdownRow> Slowdowns { get; private set; } = [];

    [ObservableProperty]
    public partial string PastText { get; private set; } = "";

    public int SlowdownCount => _past?.Slowdowns.Count ?? 0;

    public bool HasSlowdowns => Slowdowns.Count > 0;

    public bool HasNoSlowdown => !HasSlowdowns;

    public bool ShowsPast => HasExtras && _past is not null;

    [ObservableProperty]
    public partial AlertLevel Level { get; private set; }

    [ObservableProperty]
    public partial DiagnosisText? Diagnosis { get; private set; }

    [ObservableProperty]
    public partial string LevelText { get; private set; } = "";

    [ObservableProperty]
    public partial string ActionText { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasAction { get; private set; }

    public ObservableCollection<MeasureSlot> Measures { get; } = [];

    public ObservableCollection<ProgramLineSlot> Greediest { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSummaryShown))]
    public partial bool AreDetailsShown { get; set; }

    public bool IsSummaryShown => !AreDetailsShown;

    public int LanguageIndex
    {
        get => Text.Language == Localizer.French ? 1 : 0;
        set => Text.Use(value == 1 ? Localizer.French : Localizer.English);
    }

    public void Show(
        SystemSnapshot snapshot,
        Verdict verdict,
        IReadOnlyList<ProgramUsage> programs,
        IReadOnlyList<SystemSnapshot> history)
    {
        _snapshot = snapshot;
        _verdict = verdict;
        _programs = programs;
        _history = history;
        Refresh();
        ShowHistory();
        State = PageState.Ready;
    }

    public void Show(RecentPast past)
    {
        _past = past;
        RefreshPast();
        OnPropertyChanged(nameof(ShowsPast));
    }

    protected override void OnLanguageChanged()
    {
        Refresh();
        RefreshPast();
        base.OnLanguageChanged();
    }

    private void Refresh()
    {
        if (_snapshot is not { } snapshot)
        {
            return;
        }

        Level = _verdict.Main.Level;
        LevelText = Text[MeasureViewModel.LevelKey(Level)];
        Diagnosis = DiagnosisText.From(_verdict.Main, snapshot);
        HasAction = Level != AlertLevel.Calm;
        ActionText = Text[_verdict.Main.Cause == Measure.Disk ? "home.action.disk" : "home.action.programs"];
        Measures.Update(
            [.. Enum.GetValues<Measure>().Select(measure => ($"{measure}", MeasureViewModel.From(measure, snapshot, _verdict)))],
            (key, measure) => new MeasureSlot(key, measure));
        Greediest.Update(
            [
                .. ProgramRanking.Greediest(_programs, snapshot.MemoryTotal, GreediestCount).Select(program => (program.Id, new ProgramLine(
                    program.Id,
                    program.Name,
                    program.Name[..1],
                    _pictures[program.Id],
                    Format.SmallPercent(program.ProcessorPercent),
                    Format.Size(program.MemoryBytes),
                    Format.Speed(program.DiskBytesPerSecond)))),
            ],
            (key, line) => new ProgramLineSlot(key, line));
    }

    private void RefreshPast()
    {
        if (_past is not { } past || _snapshot is not { } snapshot)
        {
            return;
        }

        var watched = snapshot.Time - past.WatchedSince;
        PastText = watched >= TimeSpan.FromMinutes(59)
            ? Text["past.nothing.hour"]
            : Text.Format("past.nothing.since", ("time", Format.Hour(past.WatchedSince)));
        SlowdownRow[] rows =
        [
            .. past.Slowdowns.OrderByDescending(slowdown => slowdown.Start).Take(ShownSlowdowns).Select(slowdown => new SlowdownRow(
                slowdown.Level,
                Text[MeasureViewModel.LevelKey(slowdown.Level)],
                Text.Format(
                    slowdown.IsOngoing ? "past.row.ongoing" : "past.row",
                    ("time", Format.Hour(slowdown.Start)),
                    ("duration", Format.Minutes(Math.Max(1, (int)slowdown.Duration.TotalMinutes))),
                    ("measure", Text[slowdown.Cause switch
                    {
                        Measure.Processor => "past.processor",
                        Measure.Memory => "past.memory",
                        Measure.Graphics => "past.graphics",
                        _ => "past.disk",
                    }])),
                slowdown.Programs.Count > 0
                    ? Text.Format("past.programs", ("programs", string.Join(", ", slowdown.Programs)))
                    : Text["past.programs.unknown"])),
        ];
        if (!rows.SequenceEqual(Slowdowns))
        {
            Slowdowns = rows;
        }
    }

    partial void OnAreDetailsShownChanged(bool value) => ShowHistory();

    private void ShowHistory()
    {
        if (AreDetailsShown)
        {
            History.Show(_history, _verdict);
        }
    }

    [RelayCommand]
    private void Act() => _goTo(_verdict.Main.Cause);

    [RelayCommand]
    private void SeePrograms() => _goTo(null);

    [RelayCommand]
    private void ToggleDetails() => AreDetailsShown = !AreDetailsShown;
}
