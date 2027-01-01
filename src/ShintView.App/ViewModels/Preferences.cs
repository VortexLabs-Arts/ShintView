using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public sealed partial class Preferences : ObservableObject
{
    private readonly TimeProvider _clock;
    private DateTimeOffset? _quietUntil;

    public Preferences(AppSettings? settings = null, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        settings ??= new AppSettings();
        HasFinishedWelcome = settings.HasFinishedWelcome;
        Appearance = settings.Appearance;
        StartsWithWindows = settings.StartsWithWindows;
        ShowsWidget = settings.ShowsWidget;
        LooksForUpdates = settings.LooksForUpdates;
        Widget = settings.Widget;
        WorkInProgress = settings.WorkInProgress;
        WidgetPlace = settings.WidgetPlace;
        SavedStyles = settings.SavedStyles;
        Thresholds = settings.Thresholds;
        WatchSound = settings.WatchSound;
        HighSound = settings.HighSound;
        CriticalSound = settings.CriticalSound;
        Volume = settings.Volume;
        Quiet = settings.Quiet;
        _quietUntil = settings.QuietUntil;
        ChosenAi = settings.ChosenAi;
    }

    [ObservableProperty]
    public partial bool HasFinishedWelcome { get; set; }

    [ObservableProperty]
    public partial Appearance Appearance { get; set; }

    [ObservableProperty]
    public partial bool StartsWithWindows { get; set; }

    [ObservableProperty]
    public partial bool ShowsWidget { get; set; }

    [ObservableProperty]
    public partial bool LooksForUpdates { get; set; }

    [ObservableProperty]
    public partial WidgetStyle Widget { get; set; }

    [ObservableProperty]
    public partial WidgetStyle? WorkInProgress { get; set; }

    [ObservableProperty]
    public partial WidgetPlace WidgetPlace { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<SavedStyle> SavedStyles { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MeasureThresholds> Thresholds { get; set; }

    [ObservableProperty]
    public partial AlertSound WatchSound { get; set; }

    [ObservableProperty]
    public partial AlertSound HighSound { get; set; }

    [ObservableProperty]
    public partial AlertSound CriticalSound { get; set; }

    [ObservableProperty]
    public partial double Volume { get; set; }

    [ObservableProperty]
    public partial Quiet Quiet { get; set; }

    [ObservableProperty]
    public partial ChosenAi? ChosenAi { get; set; }

    public bool IsQuietNow()
    {
        if (QuietTime.HasEnded(Quiet, _quietUntil, _clock.GetLocalNow()))
        {
            Quiet = Quiet.Off;
        }

        return Quiet != Quiet.Off;
    }

    public AlertSound SoundOf(AlertLevel level) => level switch
    {
        AlertLevel.Watch => WatchSound,
        AlertLevel.High => HighSound,
        AlertLevel.Critical => CriticalSound,
        _ => AlertSound.None,
    };

    public AppSettings ToSettings() => new()
    {
        Language = Texts.Current.Language,
        HasFinishedWelcome = HasFinishedWelcome,
        Appearance = Appearance,
        StartsWithWindows = StartsWithWindows,
        ShowsWidget = ShowsWidget,
        LooksForUpdates = LooksForUpdates,
        Widget = Widget,
        WorkInProgress = WorkInProgress,
        WidgetPlace = WidgetPlace,
        SavedStyles = SavedStyles,
        Thresholds = Thresholds,
        WatchSound = WatchSound,
        HighSound = HighSound,
        CriticalSound = CriticalSound,
        Volume = Volume,
        Quiet = Quiet,
        QuietUntil = _quietUntil,
        ChosenAi = ChosenAi,
    };

    partial void OnQuietChanged(Quiet value) => _quietUntil = QuietTime.EndOf(value, _clock.GetLocalNow());
}
