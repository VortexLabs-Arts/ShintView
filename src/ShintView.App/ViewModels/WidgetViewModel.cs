using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record WidgetLine(MeasureViewModel Measure, IReadOnlyList<double> Points, MeasureThresholds? Thresholds)
{
    public bool HasCurve => Points.Count > 1 && Measure.IsAvailable && Measure.Measure != Core.Measures.Measure.Disk;

    public bool HasBar => Measure.IsAvailable && !HasCurve;
}

public sealed partial class WidgetViewModel : ObservableObject
{
    private const int LastMinute = 60;

    private SystemSnapshot? _snapshot;
    private Diagnosis _diagnosis = Diagnosis.Fine;
    private ProgramUsage? _greediest;
    private IReadOnlyList<SystemSnapshot> _history = [];

    public WidgetViewModel(WidgetStyle style, IReadOnlyList<MeasureThresholds> thresholds)
    {
        Style = style;
        Thresholds = thresholds;
        Texts.Current.PropertyChanged += (_, _) => Refresh();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMini), nameof(IsNormal), nameof(IsComplete))]
    public partial WidgetStyle Style { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MeasureThresholds> Thresholds { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<WidgetLine> Lines { get; private set; } = [];

    [ObservableProperty]
    public partial AlertLevel Level { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string GreediestText { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasLines { get; private set; }

    public bool IsMini => Style.Model == WidgetModel.Mini;

    public bool IsNormal => Style.Model == WidgetModel.Normal;

    public bool IsComplete => Style.Model == WidgetModel.Complete;

    public void Show(
        SystemSnapshot snapshot, Diagnosis diagnosis, ProgramUsage? greediest, IReadOnlyList<SystemSnapshot> history)
    {
        _snapshot = snapshot;
        _diagnosis = diagnosis;
        _greediest = greediest;
        _history = history;
        Refresh();
    }

    partial void OnStyleChanged(WidgetStyle value) => Refresh();

    partial void OnThresholdsChanged(IReadOnlyList<MeasureThresholds> value) => Refresh();

    private void Refresh()
    {
        if (_snapshot is not { } snapshot)
        {
            return;
        }

        var lastMinute = _history.Skip(Math.Max(0, _history.Count - LastMinute)).ToArray();
        Lines =
        [
            .. Style.Values.Where(value => value.IsShown).Select(value => new WidgetLine(
                WithoutYellow(MeasureViewModel.From(value.Measure, snapshot, _diagnosis, Thresholds)),
                [.. lastMinute.Select(past => past.PercentOf(value.Measure) ?? 0)],
                Thresholds.FirstOrDefault(threshold => threshold.Measure == value.Measure))),
        ];
        HasLines = Lines.Count > 0;
        Level = _diagnosis.Level == AlertLevel.Watch ? AlertLevel.Calm : _diagnosis.Level;
        Title = Texts.Current[Level == AlertLevel.Calm ? "widget.calm" : $"diagnosis.{_diagnosis.Message}.short"];
        GreediestText = _greediest is { } program
            ? Texts.Current.Format("widget.greediest", ("program", program.Name))
            : "";
    }

    private static MeasureViewModel WithoutYellow(MeasureViewModel measure) =>
        measure.Level == AlertLevel.Watch ? measure with { Level = AlertLevel.Calm } : measure;
}
