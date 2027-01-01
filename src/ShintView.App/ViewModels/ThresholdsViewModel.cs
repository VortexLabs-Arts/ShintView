using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.App.ViewModels;

public sealed partial class ThresholdRow : ObservableObject
{
    private readonly Action<MeasureThresholds> _changed;
    private MeasureThresholds _value;

    public ThresholdRow(MeasureThresholds value, Action<MeasureThresholds> changed)
    {
        _value = value;
        _changed = changed;
    }

    public Measure Measure => _value.Measure;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Duration { get; set; } = "";

    [ObservableProperty]
    public partial string WatchLabel { get; set; } = "";

    [ObservableProperty]
    public partial string HighLabel { get; set; } = "";

    [ObservableProperty]
    public partial string CriticalLabel { get; set; } = "";

    public bool HasWatch => _value.Watch is not null;

    public decimal? Watch
    {
        get => (decimal?)_value.Watch?.Percent;
        set => Change(value, 1, _value.High.Percent - 1, percent => _value with { Watch = _value.Watch! with { Percent = percent } });
    }

    public decimal? High
    {
        get => (decimal)_value.High.Percent;
        set => Change(
            value,
            (_value.Watch?.Percent ?? 0) + 1,
            _value.Critical.Percent - 1,
            percent => _value with { High = _value.High with { Percent = percent } });
    }

    public decimal? Critical
    {
        get => (decimal)_value.Critical.Percent;
        set => Change(
            value, _value.High.Percent + 1, 100, percent => _value with { Critical = _value.Critical with { Percent = percent } });
    }

    public void Use(MeasureThresholds value)
    {
        if (_value != value)
        {
            _value = value;
            OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));
        }
    }

    private void Change(decimal? value, double minimum, double maximum, Func<double, MeasureThresholds> change)
    {
        if (value is not { } number)
        {
            return;
        }

        var next = change(Math.Clamp((double)number, minimum, maximum));
        if (next == _value)
        {
            return;
        }

        _value = next;
        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));
        _changed(next);
    }
}

public sealed class ThresholdsViewModel : PageViewModel
{
    private readonly Preferences _preferences;

    public ThresholdsViewModel(Preferences preferences)
    {
        _preferences = preferences;
        Rows = [.. preferences.Thresholds.Select(threshold => new ThresholdRow(threshold, Save))];
        preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.Thresholds))
            {
                Load();
            }
        };
        Load();
    }

    public IReadOnlyList<ThresholdRow> Rows { get; }

    protected override void OnLanguageChanged()
    {
        Load();
        base.OnLanguageChanged();
    }

    private void Save(MeasureThresholds changed) => _preferences.Thresholds =
        [.. _preferences.Thresholds.Select(threshold => threshold.Measure == changed.Measure ? changed : threshold)];

    private void Load()
    {
        foreach (var (row, value) in Rows.Zip(_preferences.Thresholds))
        {
            row.Use(value);
            row.Name = Text[$"{MeasureViewModel.NameKey(value.Measure)}.any"];
            row.Duration = Describe(value);
            row.WatchLabel = Label(row.Name, "level.watch");
            row.HighLabel = Label(row.Name, "level.high");
            row.CriticalLabel = Label(row.Name, "level.critical");
        }
    }

    private static string Label(string measure, string levelKey) =>
        Text.Format("alerts.cell", ("measure", measure), ("level", Text[levelKey]));

    private static string Describe(MeasureThresholds value)
    {
        if (value.High.Duration == TimeSpan.Zero)
        {
            return Text["alerts.at.once"];
        }

        return value.High.Duration < TimeSpan.FromMinutes(1)
            ? Text.Format("alerts.after.seconds", ("count", $"{value.High.Duration.TotalSeconds:0}"))
            : Text.Format(
                "alerts.after.minutes",
                ("high", $"{value.High.Duration.TotalMinutes:0}"),
                ("critical", $"{value.Critical.Duration.TotalMinutes:0}"));
    }
}
