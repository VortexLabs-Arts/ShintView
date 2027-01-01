using System.Collections.ObjectModel;
using Avalonia.Layout;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed record WidgetLine(
    MeasureViewModel Measure,
    string Digits,
    bool AreDigitsColored,
    IReadOnlyList<double> Points,
    MeasureThresholds? Thresholds,
    WidgetDisplay Display)
{
    public bool HasCurve => Points.Count > 1;

    public bool HasBar => Measure.IsAvailable && !HasCurve && Display == WidgetDisplay.Bar;

    public bool HasRing => Measure.IsAvailable && Display == WidgetDisplay.Ring;
}

public sealed class WidgetLineSlot(string key, WidgetLine line) : Slot<WidgetLine>(key, line);

public sealed partial class WidgetViewModel : ObservableObject
{
    private const int LastMinute = 60;
    private const string NoValue = "–";

    private SystemSnapshot? _snapshot;
    private Verdict _verdict = Verdict.Fine;
    private ProgramUsage? _greediest;
    private IReadOnlyList<SystemSnapshot> _history = [];

    public WidgetViewModel(WidgetStyle style, IReadOnlyList<MeasureThresholds> thresholds)
    {
        Style = style;
        Thresholds = thresholds;
        Texts.Current.PropertyChanged += (_, _) => Refresh();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(IsMini), nameof(IsNormal), nameof(IsNormalWithRings), nameof(IsComplete), nameof(IsNumbers), nameof(IsCreated), nameof(Direction))]
    public partial WidgetStyle Style { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MeasureThresholds> Thresholds { get; set; }

    public ObservableCollection<WidgetLineSlot> Slots { get; } = [];

    public IReadOnlyList<WidgetLine> Lines => [.. Slots.Select(slot => slot.Content)];

    [ObservableProperty]
    public partial AlertLevel Level { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string GreediestText { get; private set; } = "";

    [ObservableProperty]
    public partial PieceReading? Reading { get; private set; }

    [ObservableProperty]
    public partial bool HasLines { get; private set; }

    public bool IsMini => Style.Model == WidgetModel.Mini;

    public bool IsNormal => Style.Model == WidgetModel.Normal && Style.Display != WidgetDisplay.Ring;

    public bool IsNormalWithRings => Style is { Model: WidgetModel.Normal, Display: WidgetDisplay.Ring };

    public bool IsComplete => Style.Model == WidgetModel.Complete;

    public bool IsNumbers => Style.Model == WidgetModel.Numbers;

    public bool IsCreated => Style.Model == WidgetModel.Created;

    public Orientation Direction => Style.IsColumn ? Orientation.Vertical : Orientation.Horizontal;

    public void Show(
        SystemSnapshot snapshot, Verdict verdict, ProgramUsage? greediest, IReadOnlyList<SystemSnapshot> history)
    {
        _snapshot = snapshot;
        _verdict = verdict;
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

        GreediestText = _greediest is { } program
            ? Texts.Current.Format("widget.greediest", ("program", program.Name))
            : "";
        if (IsCreated)
        {
            Reading = Read(snapshot);
            Slots.Clear();
            HasLines = true;
            return;
        }

        Slots.Update(
            [.. Style.Values.Where(value => value.IsShown).Select(value => ($"{value.Measure}", Describe(value.Measure, snapshot)))],
            (key, line) => new WidgetLineSlot(key, line));
        HasLines = Slots.Count > 0;
        Level = _verdict.Main.Level == AlertLevel.Watch ? AlertLevel.Calm : _verdict.Main.Level;
        Title = Texts.Current[Level == AlertLevel.Calm ? "widget.calm" : $"diagnosis.{_verdict.Main.Message}.short"];
    }

    private WidgetLine Describe(Measure measure, SystemSnapshot snapshot)
    {
        var value = MeasureViewModel.From(measure, snapshot, _verdict);
        if (!IsNumbers && value.Level == AlertLevel.Watch)
        {
            value = value with { Level = AlertLevel.Calm };
        }

        var hasCurve = value.IsAvailable && IsComplete && Style.Display == WidgetDisplay.Bar && measure != Measure.Disk;
        return new WidgetLine(
            value,
            value.IsAvailable ? value.Value : NoValue,
            value.IsAvailable && (value.HasAlert || !Style.ColorsOnlyAlerts),
            hasCurve ? CurveOf(measure) : [],
            Thresholds.FirstOrDefault(threshold => threshold.Measure == measure),
            Style.Display);
    }

    private PieceReading Read(SystemSnapshot snapshot)
    {
        var limits = Style.Design!.States.Limits;
        return new PieceReading(
            [.. Enum.GetValues<Measure>().Select(Percent)],
            new SpeedReading(
                snapshot.ReceivedPerSecond,
                snapshot.SentPerSecond,
                LastMinuteOf(point => point.ReceivedPerSecond),
                LastMinuteOf(point => point.SentPerSecond)),
            snapshot.Time,
            _greediest);

        PercentReading Percent(Measure measure)
        {
            var key = MeasureViewModel.NameKey(measure);
            var percent = snapshot.PercentOf(measure);
            var usual = Thresholds.FirstOrDefault(threshold => threshold.Measure == measure);
            return new PercentReading(
                Texts.Current.Format(key, ("disk", snapshot.DiskName)),
                Texts.Current.Format($"{key}.short", ("disk", snapshot.DiskName)),
                percent,
                percent is not { } value ? AlertLevel.Calm : limits?.LevelOf(value) ?? _verdict.LevelOf(measure),
                percent is null ? [] : CurveOf(measure),
                point => limits?.LevelOf(point) ?? usual?.LevelOf(point) ?? AlertLevel.Calm);
        }
    }

    private double[] CurveOf(Measure measure) => LastMinuteOf(snapshot => snapshot.PercentOf(measure));

    private double[] LastMinuteOf(Func<SystemSnapshot, double?> value)
    {
        var points = new double[Math.Min(LastMinute, _history.Count)];
        for (var index = 0; index < points.Length; index++)
        {
            points[index] = value(_history[_history.Count - points.Length + index]) ?? 0;
        }

        return points;
    }
}
