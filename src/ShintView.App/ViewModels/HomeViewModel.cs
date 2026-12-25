using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record ProgramLine(string Name, string Initial, string Processor, string Memory, string Disk);

public sealed partial class HomeViewModel : PageViewModel
{
    private const int GreediestCount = 5;

    private readonly Preferences _preferences;
    private readonly Action<Measure?> _goTo;
    private SystemSnapshot? _snapshot;
    private Diagnosis _diagnosis = Core.Alerts.Diagnosis.Fine;
    private IReadOnlyList<ProgramUsage> _programs = [];

    public HomeViewModel(Preferences preferences, Action<Measure?> goTo)
    {
        _preferences = preferences;
        _goTo = goTo;
        History = new HistoryViewModel(preferences);
        preferences.PropertyChanged += (_, _) => Refresh();
    }

    public HistoryViewModel History { get; }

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

    [ObservableProperty]
    public partial IReadOnlyList<MeasureViewModel> Measures { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ProgramLine> Greediest { get; private set; } = [];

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
        Diagnosis diagnosis,
        IReadOnlyList<ProgramUsage> programs,
        IReadOnlyList<SystemSnapshot> history)
    {
        _snapshot = snapshot;
        _diagnosis = diagnosis;
        _programs = programs;
        Refresh();
        History.Show(history, diagnosis);
        State = PageState.Ready;
    }

    protected override void OnLanguageChanged()
    {
        Refresh();
        base.OnLanguageChanged();
    }

    private void Refresh()
    {
        if (_snapshot is not { } snapshot)
        {
            return;
        }

        Level = _diagnosis.Level;
        LevelText = Text[MeasureViewModel.LevelKey(Level)];
        Diagnosis = DiagnosisText.From(
            _diagnosis, snapshot, _programs.FirstOrDefault(program => program.Name == _diagnosis.Program));
        HasAction = Level != AlertLevel.Calm;
        ActionText = Text[_diagnosis.Cause == Measure.Disk ? "home.action.disk" : "home.action.programs"];
        Measures =
        [
            .. Enum.GetValues<Measure>()
                .Select(measure => MeasureViewModel.From(measure, snapshot, _diagnosis, _preferences.Thresholds)),
        ];
        Greediest =
        [
            .. ProgramRanking.Greediest(_programs, snapshot.MemoryTotal, GreediestCount).Select(program => new ProgramLine(
                program.Name,
                program.Name[..1],
                Format.SmallPercent(program.ProcessorPercent),
                Format.Size(program.MemoryBytes),
                Format.Speed(program.DiskBytesPerSecond))),
        ];
    }

    [RelayCommand]
    private void Act() => _goTo(_diagnosis.Cause);

    [RelayCommand]
    private void SeePrograms() => _goTo(null);

    [RelayCommand]
    private void ToggleDetails() => AreDetailsShown = !AreDetailsShown;
}
