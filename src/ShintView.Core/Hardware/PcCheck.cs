using ShintView.Core.Alerts;

namespace ShintView.Core.Hardware;

public enum CheckKind
{
    Antivirus,
    Firewall,
    WindowsVersion,
    WindowsUpdates,
    Update,
    AccountControl,
    RemoteDesktop,
    Encryption,
    SecureBoot,
    SecurityChip,
    MemoryIntegrity,
    DriveHealth,
    Devices,
    WindowsDrive,
    MemoryModules,
    MemorySpeed,
    Power,
    Restart,
    Screen,
    Cable,
    Battery,
}

public enum CheckResult
{
    Watch,
    Good,
    Unknown,
}

public sealed record PcCheck(CheckKind Kind, CheckResult Result, AlertLevel Level = AlertLevel.Calm)
{
    public PcScreen? Screen { get; init; }

    public DeviceFault? Fault { get; init; }
}

public static class PcChecks
{
    public const int LongestDaysWithoutRestart = 7;
    public const int LongestDaysWithoutUpdate = 60;
    private const long SlowCable = 100_000_000;
    private const int WornBattery = 60;
    private const double SameSpeed = 0.95;
    private const double SameHertz = 1.5;

    /// <summary>Tells what deserves attention, most serious first. A check without meaning on this PC, like the battery of a tower, is left out.</summary>
    public static IReadOnlyList<PcCheck> Of(ComponentsAnalysis analysis) => [.. All(analysis).OrderByDescending(check => check.Level)];

    /// <summary>The version of Windows and the time since the last restart are always known: alone, they do not make an analysis.</summary>
    public static bool SaysSomething(ComponentsAnalysis analysis) =>
        All(analysis).Any(check => check.Result != CheckResult.Unknown && check.Kind is not (CheckKind.WindowsVersion or CheckKind.Restart));

    public static bool IsAboutSecurity(CheckKind kind) => kind < CheckKind.DriveHealth;

    private static IEnumerable<PcCheck> All(ComponentsAnalysis analysis)
    {
        var drives = analysis.Find<DrivesPart>()?.Drives ?? [];
        yield return Told(CheckKind.DriveHealth, AreHealthy(drives), AlertLevel.Critical);

        var protection = analysis.Find<ProtectionPart>();
        yield return Told(CheckKind.Antivirus, protection?.HasAntivirus, AlertLevel.High);
        yield return Told(CheckKind.Firewall, protection?.HasFirewall, AlertLevel.High);

        var day = analysis.Day;
        yield return Told(CheckKind.WindowsVersion, WindowsSupport.Find(analysis.Find<WindowsPart>()) is { } release ? day <= release.LastUpdate : null, AlertLevel.High);
        yield return Told(CheckKind.WindowsUpdates, AreUpToDate(
            analysis.Find<InstalledUpdatesPart>()?.LastBefore(day), analysis.Find<WaitingUpdatesPart>()?.CountOn(day), day));
        yield return Told(CheckKind.Update, !analysis.Find<UpdatePart>()?.WaitsForRestart);

        var security = analysis.Find<SecurityPart>();
        yield return Told(CheckKind.AccountControl, security?.AsksBeforeChanges, AlertLevel.High);
        yield return Told(CheckKind.RemoteDesktop, !security?.AcceptsRemoteDesktop);
        yield return Told(CheckKind.Encryption, security?.IsEncrypted);
        yield return Told(CheckKind.SecureBoot, security?.StartsSafely);
        yield return Told(CheckKind.SecurityChip, security?.Chip is { } chip ? chip == SecurityChip.Current : null);
        yield return Told(CheckKind.MemoryIntegrity, security?.ProtectsMemory);

        foreach (var check in ChecksOf(analysis.Find<DevicesPart>()))
        {
            yield return check;
        }

        yield return Told(CheckKind.WindowsDrive, IsFast(drives.FirstOrDefault(drive => drive.HoldsWindows)?.Kind));

        var memory = analysis.Find<MemoryPart>();
        yield return Told(CheckKind.MemoryModules, memory is { Modules: { } modules, Slots: { } slots } ? modules > 1 || slots <= modules : null);
        yield return Told(CheckKind.MemorySpeed, memory is { Speed: { } speed, RatedSpeed: { } rated } ? speed >= rated * SameSpeed : null);

        var power = analysis.Find<PowerPart>();
        if (power is not { IsPluggedIn: false })
        {
            yield return Told(CheckKind.Power, power is { IsPluggedIn: true } ? !power.SavesEnergy : null);
        }

        yield return Told(
            CheckKind.Restart, analysis.Find<RestartPart>() is { } restart ? restart.Since.TotalDays < LongestDaysWithoutRestart : null);

        foreach (var check in ChecksOf(analysis.Find<ScreensPart>()))
        {
            yield return check;
        }

        var cable = analysis.Find<CablePart>();
        if (cable is not { IsPlugged: false })
        {
            yield return Told(CheckKind.Cable, cable?.BitsPerSecond is { } bits ? bits > SlowCable : null);
        }

        var battery = analysis.Find<BatteryPart>();
        if (battery is not { IsPresent: false })
        {
            yield return Told(CheckKind.Battery, battery?.KeptPercent is { } kept ? kept >= WornBattery : null);
        }
    }

    private static bool? AreUpToDate(DateOnly? installed, int? waiting, DateOnly day) =>
        waiting > 0 ? false
        : installed is not { } last ? null
        : day.DayNumber - last.DayNumber > LongestDaysWithoutUpdate ? false
        : waiting == 0 ? true
        : null;

    private static bool? AreHealthy(IReadOnlyList<PhysicalDrive> drives) =>
        drives.Any(drive => drive.Health is DriveHealth.Errors or DriveHealth.FailurePredicted) ? false
        : drives.Count > 0 && drives.All(drive => drive.Health == DriveHealth.Good) ? true
        : null;

    private static bool? IsFast(DriveKind? kind) => kind switch
    {
        DriveKind.HardDisk => false,
        DriveKind.Ssd or DriveKind.NvmeSsd => true,
        _ => null,
    };

    private static IEnumerable<PcCheck> ChecksOf(DevicesPart? devices) => devices is not { Faulty.Count: > 0 }
        ? [Told(CheckKind.Devices, devices is null ? null : true)]
        : devices.Faulty.Select(device => device.Fault).Distinct().Order()
            .Select(fault => Told(CheckKind.Devices, false) with { Fault = fault });

    private static IEnumerable<PcCheck> ChecksOf(ScreensPart? screens) => screens is not { Screens.Count: > 0 }
        ? [Told(CheckKind.Screen, null)]
        : screens.Screens.Select(screen => Told(
            CheckKind.Screen, screen is { Hertz: { } used, BestHertz: { } best } ? used + SameHertz >= best : null) with { Screen = screen });

    private static PcCheck Told(CheckKind kind, bool? isGood, AlertLevel level = AlertLevel.Watch) => isGood switch
    {
        true => new(kind, CheckResult.Good),
        false => new(kind, CheckResult.Watch, level),
        null => new(kind, CheckResult.Unknown),
    };
}
