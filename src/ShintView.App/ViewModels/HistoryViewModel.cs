using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed partial class HistoryCurve(Measure measure) : ObservableObject
{
    public Measure Measure { get; } = measure;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Value { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAlert))]
    public partial AlertLevel Level { get; set; }

    [ObservableProperty]
    public partial string LevelText { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<double> Points { get; set; } = [];

    [ObservableProperty]
    public partial MeasureThresholds? Thresholds { get; set; }

    [ObservableProperty]
    public partial bool IsAvailable { get; set; } = true;

    public bool HasAlert => Level != AlertLevel.Calm;
}

public sealed partial class HistoryViewModel : PageViewModel
{
    private const int MaximumPoints = 360;

    private static readonly TimeSpan[] Windows = [TimeSpan.FromHours(1), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(1)];

    private readonly Preferences _preferences;
    private IReadOnlyList<SystemSnapshot> _history = [];
    private Diagnosis _diagnosis = Diagnosis.Fine;
    private TimeSpan _offset;

    public HistoryViewModel(Preferences preferences) => _preferences = preferences;

    public IReadOnlyList<HistoryCurve> Curves { get; } = [.. Enum.GetValues<Measure>().Select(measure => new HistoryCurve(measure))];

    [ObservableProperty]
    public partial int ZoomIndex { get; set; }

    [ObservableProperty]
    public partial double? PointedShare { get; set; }

    [ObservableProperty]
    public partial string Start { get; private set; } = "";

    [ObservableProperty]
    public partial string End { get; private set; } = "";

    [ObservableProperty]
    public partial string Moment { get; private set; } = "";

    private TimeSpan Window => Windows[ZoomIndex];

    private bool CanGoEarlier => _history.Count > 0 && _history[^1].Time - _offset - Window > _history[0].Time;

    private bool CanGoLater => _offset > TimeSpan.Zero;

    public void Show(IReadOnlyList<SystemSnapshot> history, Diagnosis diagnosis)
    {
        _history = history;
        _diagnosis = diagnosis;
        Refresh();
    }

    protected override void OnLanguageChanged()
    {
        Refresh();
        base.OnLanguageChanged();
    }

    partial void OnZoomIndexChanged(int value)
    {
        _offset = TimeSpan.Zero;
        Refresh();
    }

    partial void OnPointedShareChanged(double? value) => Refresh();

    private static double[] Reduce(SystemSnapshot[] shown, Measure measure)
    {
        var step = Math.Max(1, (int)Math.Ceiling(shown.Length / (double)MaximumPoints));
        return
        [
            .. shown.Chunk(step).Select(chunk => chunk.Max(snapshot => snapshot.PercentOf(measure) ?? 0)),
        ];
    }

    private void Refresh()
    {
        if (_history.Count == 0)
        {
            return;
        }

        var end = _history[^1].Time - _offset;
        var start = end - Window;
        var shown = _history.Where(snapshot => snapshot.Time >= start && snapshot.Time <= end).ToArray();
        if (shown.Length == 0)
        {
            return;
        }

        var pointed = PointedShare is { } share ? shown[(int)Math.Round(share * (shown.Length - 1))] : shown[^1];
        foreach (var curve in Curves)
        {
            var isPresent = PointedShare is null && _offset == TimeSpan.Zero;
            var measure = isPresent
                ? MeasureViewModel.From(curve.Measure, pointed, _diagnosis, _preferences.Thresholds)
                : MeasureViewModel.From(curve.Measure, pointed, Diagnosis.Fine, _preferences.Thresholds);
            curve.Name = measure.Name;
            curve.Value = measure.Value;
            curve.Level = measure.Level;
            curve.LevelText = measure.LevelText;
            curve.IsAvailable = measure.IsAvailable;
            curve.Thresholds = _preferences.Thresholds.FirstOrDefault(threshold => threshold.Measure == curve.Measure);
            curve.Points = measure.IsAvailable ? Reduce(shown, curve.Measure) : [];
        }

        var pattern = ZoomIndex == 0 ? "t" : "T";
        Start = shown[0].Time.ToString(pattern, Text.Culture);
        End = _offset == TimeSpan.Zero ? Text["history.now"] : shown[^1].Time.ToString(pattern, Text.Culture);
        Moment = PointedShare is null ? "" : pointed.Time.ToString("T", Text.Culture);
        EarlierCommand.NotifyCanExecuteChanged();
        LaterCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanGoEarlier))]
    private void Earlier()
    {
        _offset += Window;
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanGoLater))]
    private void Later()
    {
        _offset = _offset > Window ? _offset - Window : TimeSpan.Zero;
        Refresh();
    }
}
