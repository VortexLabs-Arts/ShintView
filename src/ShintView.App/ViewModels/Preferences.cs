using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.Core.Alerts;
using ShintView.Core.Widgets;

namespace ShintView.App.ViewModels;

public enum Appearance
{
    System,
    Light,
    Dark,
}

public sealed partial class Preferences : ObservableObject
{
    [ObservableProperty]
    public partial Appearance Appearance { get; set; }

    [ObservableProperty]
    public partial bool StartsWithWindows { get; set; }

    [ObservableProperty]
    public partial bool ShowsWidget { get; set; } = true;

    [ObservableProperty]
    public partial bool LooksForUpdates { get; set; }

    [ObservableProperty]
    public partial WidgetStyle Widget { get; set; } = WidgetStyle.Default;

    [ObservableProperty]
    public partial IReadOnlyList<MeasureThresholds> Thresholds { get; set; } = MeasureThresholds.Defaults;

    [ObservableProperty]
    public partial AlertSound WatchSound { get; set; } = AlertSound.SmallBell;

    [ObservableProperty]
    public partial AlertSound HighSound { get; set; } = AlertSound.Chime;

    [ObservableProperty]
    public partial AlertSound CriticalSound { get; set; } = AlertSound.LowTwice;

    [ObservableProperty]
    public partial double Volume { get; set; } = 60;

    [ObservableProperty]
    public partial Quiet Quiet { get; set; }
}
