using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed class LevelRow : ObservableObject
{
    private readonly StatesViewModel _states;

    public LevelRow(StatesViewModel states, AlertLevel level, string nameKey, IReadOnlyList<ColorChoice> choices)
    {
        _states = states;
        Level = level;
        Name = new LiveText(nameKey);
        Color = new ColorSettingViewModel(choices, () => states.Change(states.States.With(level, Color!.Color), $"{level}"));
    }

    public AlertLevel Level { get; }

    public LiveText Name { get; }

    public ColorSettingViewModel Color { get; }

    public bool HasLimit => Level != AlertLevel.Calm && _states.HasOwnLimits;

    public bool IsCalm => Level == AlertLevel.Calm;

    public decimal? Limit
    {
        get => _states.States.Limits?.Of(Level);
        set
        {
            if (value is { } percent && _states.States.Limits is { } limits)
            {
                _states.Change(_states.States with { Limits = limits.With(Level, (int)percent) }, $"limit {Level}");
            }
        }
    }

    public void Refresh()
    {
        Color.Color = _states.States.Of(Level);
        OnPropertyChanged(new PropertyChangedEventArgs(null));
    }
}

public sealed partial class StatesViewModel : ObservableObject
{
    private readonly WorkshopViewModel _workshop;
    private readonly Preferences _preferences;
    private bool _isLoading;

    public StatesViewModel(WorkshopViewModel workshop, Preferences preferences)
    {
        _workshop = workshop;
        _preferences = preferences;
        Rows =
        [
            new(this, AlertLevel.Calm, "state.green", ChoicesFor("state.green.usual")),
            new(this, AlertLevel.Watch, "state.yellow", ChoicesFor("color.auto")),
            new(this, AlertLevel.High, "state.orange", ChoicesFor("color.auto")),
            new(this, AlertLevel.Critical, "state.red", ChoicesFor("color.auto")),
        ];
    }

    public IReadOnlyList<LevelRow> Rows { get; }

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial int LevelIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText))]
    public partial double Percent { get; set; } = 44;

    [ObservableProperty]
    public partial string Warning { get; private set; } = "";

    public string PercentText => Texts.Format.Percent(Percent);

    public WidgetStates States => _workshop.Design.States;

    public bool HasOwnLimits
    {
        get => States.Limits is not null;
        set
        {
            if (value != HasOwnLimits)
            {
                Change(States with { Limits = value ? LevelLimits.Usual : null });
            }
        }
    }

    public void Change(WidgetStates states, string? change = null)
    {
        if (!_isLoading)
        {
            _workshop.Change(_workshop.Design with { States = states }, change);
            ShowAgain();
        }
    }

    public void Refresh()
    {
        _isLoading = true;
        foreach (var row in Rows)
        {
            row.Refresh();
        }

        OnPropertyChanged(nameof(States));
        OnPropertyChanged(nameof(HasOwnLimits));
        OnPropertyChanged(nameof(PercentText));
        Warning = Warn();
        ResetCommand.NotifyCanExecuteChanged();
        _isLoading = false;
    }

    partial void OnIsOpenChanged(bool value)
    {
        if (!value)
        {
            LevelIndex = 0;
            WidgetExample.Calm.ShowIn(_workshop.Preview);
        }
    }

    partial void OnLevelIndexChanged(int value)
    {
        if (value >= 0)
        {
            ShowAgain();
        }
    }

    partial void OnPercentChanged(double value)
    {
        if (!_isLoading)
        {
            LevelIndex = -1;
            ShowAgain();
        }
    }

    private void ShowAgain()
    {
        if (LevelIndex < 0)
        {
            WidgetExample.Simulated(Percent, _preferences.Thresholds).ShowIn(_workshop.Preview);
            return;
        }

        var example = WidgetExample.At((AlertLevel)LevelIndex, _preferences.Thresholds, States.Limits);
        example.ShowIn(_workshop.Preview);
        _isLoading = true;
        Percent = Math.Round(example.Snapshot.MemoryPercent);
        _isLoading = false;
    }

    private string Warn()
    {
        if (WidgetColors.Alike(_workshop.Style) is var (first, second))
        {
            return Texts.Current.Format("state.alike", ("first", NameOf(first)), ("second", NameOf(second)));
        }

        return WidgetColors.HardToSee(_workshop.Style) is [var level, ..] ? Texts.Current.Format("state.hard", ("level", NameOf(level))) : "";
    }

    private string NameOf(AlertLevel level) => Rows[(int)level].Name.Value;

    private static ColorChoice[] ChoicesFor(string usualKey) =>
    [
        new(null, new LiveText(usualKey)),
        new(WidgetColors.Named("Widget.Leaf"), new LiveText("color.green")),
        new(WidgetColors.Named("Widget.Sea"), new LiveText("color.sea")),
        new(WidgetColors.Named("Widget.Sun"), new LiveText("color.yellow")),
        new(WidgetColors.Named("Widget.Clay"), new LiveText("color.orange")),
        new(WidgetColors.Named("Widget.Brick"), new LiveText("color.red")),
        new(WidgetColors.Named("Widget.Plum"), new LiveText("color.plum")),
    ];

    [RelayCommand(CanExecute = nameof(HasChanged))]
    private void Reset() => Change(WidgetStates.Usual);

    private bool HasChanged() => States != WidgetStates.Usual;
}
