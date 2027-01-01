using ShintView.App.Theme;
using ShintView.Core.Hardware;
using ShintView.Core.Languages;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public static class CheckText
{
    private const int MostNames = 3;
    private const double Megabit = 1e6;
    private const double Gigabit = 1e9;

    private static Localizer Text => Texts.Current;

    public static string Headline(IReadOnlyList<PcCheck> checks) => (checks.Count(IsToWatch), checks.Count(IsUnknown)) switch
    {
        (0, 0) => Text["check.headline.none"],
        (0, _) => Text["check.headline.partial"],
        (1, _) => Text["check.headline.one"],
        var (count, _) => Text.Format("check.headline.many", ("count", Texts.Format.Count(count))),
    };

    public static string DateAndGaps(ComponentsAnalysis analysis, IReadOnlyList<PcCheck> checks) => checks.Count(IsUnknown) switch
    {
        0 => Date(analysis),
        1 => $"{Date(analysis)} · {Text["check.gaps.one"]}",
        var count => $"{Date(analysis)} · {Text.Format("check.gaps.many", ("count", Texts.Format.Count(count)))}",
    };

    public static string Date(ComponentsAnalysis analysis) => Text.Format(
        "check.date", ("date", Texts.Format.Date(analysis.Time.DateTime)), ("hour", Texts.Format.Hour(analysis.Time.DateTime)));

    public static string NameOf(PcCheck check, ComponentsAnalysis analysis) =>
        check.Screen?.Name is { } screen && analysis.Find<ScreensPart>()?.Screens.Count > 1
            ? Text.Format("check.screen.named", ("name", screen))
            : Text[$"{KeyOf(check.Kind)}.name"];

    public static string WhyOf(PcCheck check) => Text[$"{KeyOf(check.Kind)}.why"];

    public static string TodoOf(PcCheck check, ComponentsAnalysis analysis) => check switch
    {
        { Result: CheckResult.Good } => Text["check.nothing"],
        { Result: CheckResult.Unknown } => Text[PageOf(check.Kind) is null ? "check.nothing" : "check.yourself"],
        { Kind: CheckKind.WindowsVersion } when WindowsSupport.Find(analysis.Find<WindowsPart>())?.CanBeExtended == true =>
            Text.Format("check.version.extended", ("date", Date(WindowsSupport.LastExtendedUpdate))),
        _ => Text[$"{KeyOf(check.Kind)}.todo"],
    };

    public static WindowsPage? PageOf(CheckKind kind) => kind switch
    {
        CheckKind.DriveHealth => WindowsPage.Drives,
        CheckKind.Antivirus or CheckKind.Firewall or CheckKind.SecureBoot or CheckKind.SecurityChip or CheckKind.MemoryIntegrity => WindowsPage.Security,
        CheckKind.WindowsVersion or CheckKind.WindowsUpdates or CheckKind.Update => WindowsPage.Update,
        CheckKind.AccountControl => WindowsPage.AccountControl,
        CheckKind.RemoteDesktop => WindowsPage.RemoteDesktop,
        CheckKind.Encryption => WindowsPage.Encryption,
        CheckKind.Devices => WindowsPage.Drivers,
        CheckKind.Power => WindowsPage.Power,
        CheckKind.Screen => WindowsPage.Display,
        CheckKind.Cable => WindowsPage.Cable,
        _ => null,
    };

    public static string FindingOf(PcCheck check, ComponentsAnalysis analysis)
    {
        if (check.Result == CheckResult.Unknown)
        {
            return check.Kind switch
            {
                CheckKind.WindowsVersion when analysis.Find<WindowsPart>()?.Build is not null => Text["check.version.unknown"],
                CheckKind.WindowsUpdates when LastUpdate(analysis) is { } last => $"{last} {Text["check.updates.silent"]}",
                _ => Text["check.unknown"],
            };
        }

        var key = $"{KeyOf(check.Kind)}.{(check.Result == CheckResult.Good ? "good" : "watch")}";
        return check.Kind switch
        {
            CheckKind.Antivirus when analysis.Find<ProtectionPart>()?.Antivirus is { } antivirus =>
                Text.Format(check.Result == CheckResult.Good ? "check.antivirus.named" : "check.antivirus.failing", ("name", antivirus)),
            CheckKind.WindowsVersion when WindowsSupport.Find(analysis.Find<WindowsPart>()) is { } release =>
                Text.Format(key, ("name", release.Name), ("date", Date(release.LastUpdate))),
            CheckKind.WindowsUpdates => UpdatesOf(check, analysis),
            CheckKind.SecurityChip when analysis.Find<SecurityPart>()?.Chip == SecurityChip.Old => Text["check.chip.old"],
            CheckKind.DriveHealth when Fails(analysis) => Text["check.drive.health.failing"],
            CheckKind.Devices when check.Fault is { } fault => Text.Format(
                fault == DeviceFault.NoDriver ? "check.devices.driver" : key, ("names", NamesOf(fault, analysis))),
            CheckKind.MemoryModules when check.Result == CheckResult.Good && analysis.Find<MemoryPart>()?.Modules is > 1 and var modules =>
                Text.Format("check.memory.modules.many", ("count", Texts.Format.Count(modules))),
            CheckKind.MemorySpeed => Text.Format(key, ("speed", MemorySpeed(analysis.Find<MemoryPart>()?.Speed)), ("rated", MemorySpeed(analysis.Find<MemoryPart>()?.RatedSpeed))),
            CheckKind.Restart => Text.Format(
                key,
                ("date", Texts.Format.Date((analysis.Time - analysis.Find<RestartPart>()!.Since).DateTime)),
                ("count", Texts.Format.Count((int)analysis.Find<RestartPart>()!.Since.TotalDays))),
            CheckKind.Screen => Text.Format(key, ("rate", PartText.Rate(check.Screen!.Hertz)!), ("best", PartText.Rate(check.Screen.BestHertz)!)),
            CheckKind.Cable => Text.Format(key, ("speed", CableSpeed(analysis.Find<CablePart>()!.BitsPerSecond!.Value))),
            CheckKind.Battery => Text.Format("part.battery.sentence", ("percent", Texts.Format.Percent(analysis.Find<BatteryPart>()!.KeptPercent!.Value))),
            _ => Text[key],
        };
    }

    private static string UpdatesOf(PcCheck check, ComponentsAnalysis analysis) => string.Join(' ', new[]
    {
        analysis.Find<WaitingUpdatesPart>()?.CountOn(analysis.Day) switch
        {
            1 => Text["check.updates.waiting.one"],
            > 1 and var count => Text.Format("check.updates.waiting.many", ("count", Texts.Format.Count(count))),
            _ => null,
        },
        LastUpdate(analysis),
        check.Result == CheckResult.Good ? Text["check.updates.none"] : null,
    }.OfType<string>());

    private static string? LastUpdate(ComponentsAnalysis analysis) => analysis.Find<InstalledUpdatesPart>()?.LastBefore(analysis.Day) is not { } last ? null
        : analysis.Day.DayNumber - last.DayNumber is > PcChecks.LongestDaysWithoutUpdate and var days
            ? Text.Format("check.updates.late", ("date", Date(last)), ("count", Texts.Format.Count(days)))
            : Text.Format("check.updates.last", ("date", Date(last)));

    private static string Date(DateOnly day) => Texts.Format.Date(day.ToDateTime(TimeOnly.MinValue));

    private static bool IsToWatch(PcCheck check) => check.Result == CheckResult.Watch;

    private static bool IsUnknown(PcCheck check) => check.Result == CheckResult.Unknown;

    private static bool Fails(ComponentsAnalysis analysis) =>
        analysis.Find<DrivesPart>()?.Drives.Any(drive => drive.Health == DriveHealth.FailurePredicted) == true;

    private static string NamesOf(DeviceFault fault, ComponentsAnalysis analysis)
    {
        var names = analysis.Find<DevicesPart>()!.Faulty
            .Where(device => device.Fault == fault)
            .Select(device => device.Name ?? Text["check.devices.unnamed"])
            .Distinct()
            .ToArray();
        var list = string.Join(", ", names.Take(MostNames));
        return names.Length > MostNames ? Text.Format("check.devices.more", ("names", list)) : list;
    }

    private static string MemorySpeed(int? speed) => speed is { } known ? PartText.MemorySpeed(known) : "";

    private static string CableSpeed(long bits)
    {
        var (value, unit) = bits >= Gigabit ? (bits / Gigabit, "Gb/s") : (bits / Megabit, "Mb/s");
        return $"{value.ToString("0.#", Text.Culture)}\u00A0{unit}";
    }

    private static string KeyOf(CheckKind kind) => kind switch
    {
        CheckKind.Antivirus => "check.antivirus",
        CheckKind.Firewall => "check.firewall",
        CheckKind.WindowsVersion => "check.version",
        CheckKind.WindowsUpdates => "check.updates",
        CheckKind.Update => "check.update",
        CheckKind.AccountControl => "check.account",
        CheckKind.RemoteDesktop => "check.remote",
        CheckKind.Encryption => "check.encryption",
        CheckKind.SecureBoot => "check.boot",
        CheckKind.SecurityChip => "check.chip",
        CheckKind.MemoryIntegrity => "check.integrity",
        CheckKind.DriveHealth => "check.drive.health",
        CheckKind.Devices => "check.devices",
        CheckKind.WindowsDrive => "check.windows.drive",
        CheckKind.MemoryModules => "check.memory.modules",
        CheckKind.MemorySpeed => "check.memory.speed",
        CheckKind.Power => "check.power",
        CheckKind.Restart => "check.restart",
        CheckKind.Screen => "check.screen",
        CheckKind.Cable => "check.cable",
        _ => "check.battery",
    };
}
