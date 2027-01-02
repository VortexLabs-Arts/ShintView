using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Languages;
using ShintView.Core.Widgets;

namespace ShintView.Core.Settings;

public enum Appearance
{
    System,
    Light,
    Dark,
}

public sealed record SavedStyle(string Name, WidgetStyle Style)
{
    public const int MaximumLength = 40;

    public bool IsValid => Name is { Length: > 0 and <= MaximumLength } && Style is { IsValid: true };
}

public enum DiskPane
{
    None,
    Map,
    Folders,
}

public sealed record AppSettings
{
    public string Language { get; init; } = Localizer.English;

    public bool HasFinishedWelcome { get; init; }

    public Appearance Appearance { get; init; }

    public bool StartsWithWindows { get; init; }

    public bool ShowsWidget { get; init; } = true;

    public DateTimeOffset? WidgetHiddenUntil { get; init; }

    public bool LooksForUpdates { get; init; }

    public WidgetStyle Widget { get; init; } = WidgetStyle.Default;

    public WidgetStyle? WorkInProgress { get; init; }

    public WidgetPlace WidgetPlace { get; init; } = WidgetPlace.Default;

    public IReadOnlyList<SavedStyle> SavedStyles { get; init; } = [];

    public IReadOnlyList<MeasureThresholds> Thresholds { get; init; } = MeasureThresholds.Defaults;

    public AlertSound WatchSound { get; init; } = AlertSound.SmallBell;

    public AlertSound HighSound { get; init; } = AlertSound.Chime;

    public AlertSound CriticalSound { get; init; } = AlertSound.LowTwice;

    public double Volume { get; init; } = 60;

    public Quiet Quiet { get; init; }

    public DateTimeOffset? QuietUntil { get; init; }

    public ChosenAi? ChosenAi { get; init; }

    public PowerSupplyNote? PowerSupply { get; init; }

    public double DiskMapShare { get; init; } = 0.6;

    public DiskPane EnlargedDiskPane { get; init; }
}
