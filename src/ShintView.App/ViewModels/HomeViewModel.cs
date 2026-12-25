using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed record ProgramLine(string Name, string Initial, Bitmap? Picture, string Processor, string Memory, string Disk);

public sealed class ProgramLineSlot(string key, ProgramLine line) : Slot<ProgramLine>(key, line);

public sealed class MeasureSlot(string key, MeasureViewModel measure) : Slot<MeasureViewModel>(key, measure);

public sealed partial class HomeViewModel : PageViewModel
{
    private const int GreediestCount = 5;

    private readonly ProgramPictures _pictures;
    private readonly Action<Measure?> _goTo;
    private SystemSnapshot? _snapshot;
    private Verdict _verdict = Verdict.Fine;
    private IReadOnlyList<ProgramUsage> _programs = [];
    private IReadOnlyList<SystemSnapshot> _history = [];

    public HomeViewModel(Preferences preferences, ProgramPictures pictures, Action<Measure?> goTo)
    {
        _pictures = pictures;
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
                    program.Name,
                    program.Name[..1],
                    _pictures[program.Id],
                    Format.SmallPercent(program.ProcessorPercent),
                    Format.Size(program.MemoryBytes),
                    Format.Speed(program.DiskBytesPerSecond)))),
            ],
            (key, line) => new ProgramLineSlot(key, line));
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
