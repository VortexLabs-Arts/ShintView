using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Hardware;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class CheckTests
{
    public static TheoryData<string, CheckKind, PcPart, CheckResult, string> Cases => new()
    {
        { "screen, normal", CheckKind.Screen, Screen(143.98, 144), CheckResult.Good, "144 Hz, the maximum at this definition." },
        { "screen, to look at", CheckKind.Screen, Screen(60, 144), CheckResult.Watch, "60 Hz, while it can reach 144 Hz at this definition." },
        { "screen, unknown", CheckKind.Screen, Screen(60, null), CheckResult.Unknown, Unknown },
        { "no screen", CheckKind.Screen, new ScreensPart([]), CheckResult.Unknown, Unknown },
        { "modules, normal", CheckKind.MemoryModules, new MemoryPart { Modules = 2, Slots = 4 }, CheckResult.Good, "2 modules are installed." },
        { "modules, one slot", CheckKind.MemoryModules, new MemoryPart { Modules = 1, Slots = 1 }, CheckResult.Good, "No free slot: nothing to add." },
        { "modules, to look at", CheckKind.MemoryModules, new MemoryPart { Modules = 1, Slots = 2 }, CheckResult.Watch, "Only one module, while a slot is free." },
        { "modules, unknown", CheckKind.MemoryModules, new MemoryPart(), CheckResult.Unknown, Unknown },
        { "speed, normal", CheckKind.MemorySpeed, new MemoryPart { Speed = 5986, RatedSpeed = 6000 }, CheckResult.Good, "5,986 MT/s. Windows reports no higher speed." },
        { "speed, to look at", CheckKind.MemorySpeed, new MemoryPart { Speed = 4800, RatedSpeed = 6000 }, CheckResult.Watch, "4,800 MT/s, while the modules can reach 6,000 MT/s." },
        { "speed, unknown", CheckKind.MemorySpeed, new MemoryPart { Speed = 4800 }, CheckResult.Unknown, Unknown },
        { "Windows disk, normal", CheckKind.WindowsDrive, WindowsOn(DriveKind.NvmeSsd), CheckResult.Good, "Windows is on an SSD, a fast disk." },
        { "Windows disk, to look at", CheckKind.WindowsDrive, WindowsOn(DriveKind.HardDisk), CheckResult.Watch, "Windows is on a hard disk, slower than an SSD." },
        { "Windows disk, unknown", CheckKind.WindowsDrive, WindowsOn(DriveKind.Unknown), CheckResult.Unknown, Unknown },
        { "another hard disk", CheckKind.WindowsDrive, new DrivesPart([new PhysicalDrive { Kind = DriveKind.HardDisk }]), CheckResult.Unknown, Unknown },
        { "health, normal", CheckKind.DriveHealth, Healths(DriveHealth.Good), CheckResult.Good, "Windows reports no problem." },
        { "health, errors", CheckKind.DriveHealth, Healths(DriveHealth.Good, DriveHealth.Errors), CheckResult.Watch, "Windows reports errors on a disk." },
        { "health, failure", CheckKind.DriveHealth, Healths(DriveHealth.Errors, DriveHealth.FailurePredicted), CheckResult.Watch, "Windows expects a disk to fail." },
        { "health, unknown", CheckKind.DriveHealth, Healths(DriveHealth.Good, DriveHealth.Unknown), CheckResult.Unknown, Unknown },
        { "battery, normal", CheckKind.Battery, new BatteryPart { DesignedCapacity = 100, FullCapacity = 84 }, CheckResult.Good, "It still holds 84% of what it held when new." },
        { "battery, to look at", CheckKind.Battery, new BatteryPart { DesignedCapacity = 100, FullCapacity = 41 }, CheckResult.Watch, "It still holds 41% of what it held when new." },
        { "battery, unknown", CheckKind.Battery, new BatteryPart(), CheckResult.Unknown, Unknown },
        { "devices, normal", CheckKind.Devices, new DevicesPart([]), CheckResult.Good, "No device in error." },
        { "devices, failing", CheckKind.Devices, new DevicesPart([new(DeviceFault.Failing, "Sound card")]), CheckResult.Watch, "Windows reports a problem: Sound card." },
        { "devices, no driver", CheckKind.Devices, new DevicesPart([new(DeviceFault.NoDriver, null)]), CheckResult.Watch, "A driver is missing: a device without a name." },
        { "cable, normal", CheckKind.Cable, Cable(2_500_000_000), CheckResult.Good, "Connected at 2.5 Gb/s." },
        { "cable, to look at", CheckKind.Cable, Cable(100_000_000), CheckResult.Watch, "Connected at only 100 Mb/s." },
        { "cable, unknown", CheckKind.Cable, Cable(null), CheckResult.Unknown, Unknown },
        { "restart, normal", CheckKind.Restart, new RestartPart(TimeSpan.FromDays(6.9)), CheckResult.Good, "On 7 Mar 2026." },
        { "restart, to look at", CheckKind.Restart, new RestartPart(TimeSpan.FromDays(7)), CheckResult.Watch, "On 7 Mar 2026, 7 days before this analysis." },
        { "update, normal", CheckKind.Update, new UpdatePart(false), CheckResult.Good, "No update is waiting for a restart." },
        { "update, to look at", CheckKind.Update, new UpdatePart(true), CheckResult.Watch, "An update is waiting for a restart." },
        { "power, normal", CheckKind.Power, Power(true, false), CheckResult.Good, "The PC is plugged in and Windows is not in an energy saving mode." },
        { "power, to look at", CheckKind.Power, Power(true, true), CheckResult.Watch, "The PC is plugged in, but Windows saves energy." },
        { "power, unknown mode", CheckKind.Power, Power(true, null), CheckResult.Unknown, Unknown },
        { "power, unknown plug", CheckKind.Power, Power(null, true), CheckResult.Unknown, Unknown },
        { "antivirus, normal", CheckKind.Antivirus, new ProtectionPart { HasAntivirus = true, Antivirus = "Avast" }, CheckResult.Good, "Avast: active, according to Windows." },
        { "antivirus without a name", CheckKind.Antivirus, new ProtectionPart { HasAntivirus = true }, CheckResult.Good, "Active, according to Windows." },
        { "named antivirus, to look at", CheckKind.Antivirus, new ProtectionPart { HasAntivirus = false, Antivirus = "Avast" }, CheckResult.Watch, "Avast: Windows says it is off or out of date." },
        { "only the name of the antivirus", CheckKind.Antivirus, new ProtectionPart { Antivirus = "Avast" }, CheckResult.Unknown, Unknown },
        { "antivirus, to look at", CheckKind.Antivirus, new ProtectionPart { HasAntivirus = false }, CheckResult.Watch, "Windows says it is off or out of date." },
        { "antivirus, unknown", CheckKind.Antivirus, new ProtectionPart(), CheckResult.Unknown, Unknown },
        { "firewall, normal", CheckKind.Firewall, new ProtectionPart { HasFirewall = true }, CheckResult.Good, "Active, according to Windows." },
        { "firewall, to look at", CheckKind.Firewall, new ProtectionPart { HasFirewall = false }, CheckResult.Watch, "Windows says it is off or badly set." },
        { "firewall, unknown", CheckKind.Firewall, new ProtectionPart(), CheckResult.Unknown, Unknown },
        { "version, normal", CheckKind.WindowsVersion, Windows("Core", "26200.7462"), CheckResult.Good, "Windows 11 25H2: Microsoft plans updates until 12 Oct 2027." },
        { "version of a company, normal", CheckKind.WindowsVersion, Windows("Enterprise", "22631.4602"), CheckResult.Good, "Windows 11 23H2: Microsoft plans updates until 10 Nov 2026." },
        { "version, to look at", CheckKind.WindowsVersion, Windows("Professional", "22631.4602"), CheckResult.Watch, "Windows 11 23H2: Microsoft stopped its normal updates on 11 Nov 2025." },
        { "version, Windows 10", CheckKind.WindowsVersion, Windows("Core", "19045.5247"), CheckResult.Watch, "Windows 10 22H2: Microsoft stopped its normal updates on 14 Oct 2025." },
        { "version, other edition", CheckKind.WindowsVersion, Windows("EnterpriseS", "26100.2605"), CheckResult.Unknown, UnknownVersion },
        { "version, server", CheckKind.WindowsVersion, Windows("ServerDatacenter", "26100.2605"), CheckResult.Unknown, UnknownVersion },
        { "version, not known yet", CheckKind.WindowsVersion, Windows("Core", "29999.1"), CheckResult.Unknown, UnknownVersion },
        { "version, unexpected", CheckKind.WindowsVersion, Windows("Core", "-26200"), CheckResult.Unknown, UnknownVersion },
        { "version, without edition", CheckKind.WindowsVersion, Windows(null, "26200.7462"), CheckResult.Unknown, UnknownVersion },
        { "version, unknown", CheckKind.WindowsVersion, new WindowsPart { EditionId = "Core" }, CheckResult.Unknown, Unknown },
        { "restart for an update, unknown", CheckKind.Update, new WindowsPart(), CheckResult.Unknown, Unknown },
        { "account control, normal", CheckKind.AccountControl, new SecurityPart { AsksBeforeChanges = true }, CheckResult.Good, "Windows asks before a program makes an important change." },
        { "account control, to look at", CheckKind.AccountControl, new SecurityPart { AsksBeforeChanges = false }, CheckResult.Watch, "Windows lets programs make important changes without asking." },
        { "account control, unknown", CheckKind.AccountControl, new SecurityPart(), CheckResult.Unknown, Unknown },
        { "remote desktop, normal", CheckKind.RemoteDesktop, new SecurityPart { AcceptsRemoteDesktop = false }, CheckResult.Good, "Off." },
        { "remote desktop, to look at", CheckKind.RemoteDesktop, new SecurityPart { AcceptsRemoteDesktop = true }, CheckResult.Watch, "On: another PC can ask to connect to this one." },
        { "remote desktop, unknown", CheckKind.RemoteDesktop, new SecurityPart(), CheckResult.Unknown, Unknown },
        { "encryption, normal", CheckKind.Encryption, new SecurityPart { IsEncrypted = true }, CheckResult.Good, "On." },
        { "encryption, to look at", CheckKind.Encryption, new SecurityPart { IsEncrypted = false }, CheckResult.Watch, "Off." },
        { "encryption, unknown", CheckKind.Encryption, new SecurityPart(), CheckResult.Unknown, Unknown },
        { "secure boot, normal", CheckKind.SecureBoot, new SecurityPart { StartsSafely = true }, CheckResult.Good, "On." },
        { "secure boot, to look at", CheckKind.SecureBoot, new SecurityPart { StartsSafely = false }, CheckResult.Watch, "Off." },
        { "secure boot, unknown", CheckKind.SecureBoot, new SecurityPart(), CheckResult.Unknown, Unknown },
        { "chip, normal", CheckKind.SecurityChip, new SecurityPart { Chip = SecurityChip.Current }, CheckResult.Good, "Present, version 2.0." },
        { "chip, old", CheckKind.SecurityChip, new SecurityPart { Chip = SecurityChip.Old }, CheckResult.Watch, "Present, but in an old version." },
        { "chip, missing", CheckKind.SecurityChip, new SecurityPart { Chip = SecurityChip.Missing }, CheckResult.Watch, "Windows sees none." },
        { "chip, unknown", CheckKind.SecurityChip, new SecurityPart(), CheckResult.Unknown, Unknown },
        { "memory integrity, normal", CheckKind.MemoryIntegrity, new SecurityPart { ProtectsMemory = true }, CheckResult.Good, "On." },
        { "memory integrity, to look at", CheckKind.MemoryIntegrity, new SecurityPart { ProtectsMemory = false }, CheckResult.Watch, "Off." },
        { "memory integrity, unknown", CheckKind.MemoryIntegrity, new SecurityPart(), CheckResult.Unknown, Unknown },
    };

    private static string Unknown => "Windows does not give this information.";

    private static string UnknownVersion => "ShintView does not know until when Microsoft updates this version.";

    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public void EachCheckSaysWhatWindowsSays(string name, CheckKind kind, PcPart part, CheckResult result, string finding)
    {
        Texts.Current.Use("en");
        var analysis = Of(part);
        var check = Assert.Single(PcChecks.Of(analysis), check => check.Kind == kind);
        Assert.True(check.Result == result, $"{name}: {check.Result}");
        Assert.Equal(finding, CheckText.FindingOf(check, analysis).Replace('\u00A0', ' '));
        Assert.Equal(result == CheckResult.Watch, check.Level != AlertLevel.Calm);
    }

    [Theory]
    [InlineData(CheckKind.Restart)]
    [InlineData(CheckKind.Update)]
    [InlineData(CheckKind.Devices)]
    [InlineData(CheckKind.Cable)]
    [InlineData(CheckKind.Power)]
    [InlineData(CheckKind.Battery)]
    [InlineData(CheckKind.Antivirus)]
    [InlineData(CheckKind.Firewall)]
    [InlineData(CheckKind.WindowsVersion)]
    [InlineData(CheckKind.WindowsUpdates)]
    [InlineData(CheckKind.AccountControl)]
    [InlineData(CheckKind.RemoteDesktop)]
    [InlineData(CheckKind.Encryption)]
    [InlineData(CheckKind.SecureBoot)]
    [InlineData(CheckKind.SecurityChip)]
    [InlineData(CheckKind.MemoryIntegrity)]
    public void WhatWasNotReadIsNeverAProblem(CheckKind kind)
    {
        var checks = PcChecks.Of(Of(new WindowsPart()));
        Assert.Equal(CheckResult.Unknown, Assert.Single(checks, check => check.Kind == kind).Result);
        Assert.DoesNotContain(checks, check => check.Result != CheckResult.Unknown);
    }

    [Fact]
    public void WhatHasNoMeaningOnThisPcIsLeftOut()
    {
        var checks = PcChecks.Of(Of(new CablePart(), Power(false, true), new BatteryPart { IsPresent = false }));
        Assert.DoesNotContain(checks, check => check.Kind is CheckKind.Cable or CheckKind.Power or CheckKind.Battery);
    }

    [Fact]
    public void TheMostSeriousComesFirstAndAScreenIsNeverSerious()
    {
        var checks = PcChecks.Of(Of(
            Screen(60, 144), WindowsOn(DriveKind.HardDisk) with { Drives = [new PhysicalDrive { Health = DriveHealth.Errors }] },
            new ProtectionPart { HasAntivirus = false }));
        Assert.Equal([CheckKind.DriveHealth, CheckKind.Antivirus, CheckKind.Screen], checks.Where(check => check.Result == CheckResult.Watch).Select(check => check.Kind));
        Assert.Equal([AlertLevel.Critical, AlertLevel.High, AlertLevel.Watch], checks.Where(check => check.Result == CheckResult.Watch).Select(check => check.Level));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(22, null)]
    [InlineData(29, null)]
    [InlineData(32, null)]
    [InlineData(45, null)]
    [InlineData(28, DeviceFault.NoDriver)]
    [InlineData(10, DeviceFault.Failing)]
    [InlineData(43, DeviceFault.Failing)]
    public void ADeviceTurnedOffOnPurposeIsNotAProblem(int code, DeviceFault? fault) => Assert.Equal(fault, DeviceProblem.FaultOf(code));

    [Fact]
    public void TheBestRateIsTheOneOfTheDefinitionInUse()
    {
        var used = new ScreenMode(2560, 1440, 32, 60, false);
        Assert.Equal(144, ScreenMode.BestHertz(used, [
            used, used with { Hertz = 144 }, used with { Hertz = 240, Width = 1920, Height = 1080 },
            used with { Hertz = 165, IsInterlaced = true }, used with { Hertz = 200, Colors = 16 }]));
        Assert.Null(ScreenMode.BestHertz(used, [used with { Hertz = 0 }, used with { Hertz = 1 }]));
        Assert.Null(ScreenMode.BestHertz(used, []));
    }

    [Fact]
    public void TheRatedSpeedOfTheMemoryIsRead()
    {
        var table = SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1), SampleMemoryTable.Module(1, 16384, 0x22, 6000, realSpeed: 4800), SampleMemoryTable.Module(1, 16384, 0x22, 5600, realSpeed: 4800));
        Assert.Equal((4800, 5600), (MemoryTable.Read(table).Speed, MemoryTable.Read(table).RatedSpeed));
    }

    [Theory]
    [InlineData(2133, 1067, null)]
    [InlineData(3200, 1600, null)]
    [InlineData(6000, 4800, 4800)]
    [InlineData(3600, 2133, 2133)]
    public void ASpeedGivenInAnotherUnitIsNotBelieved(int rated, int used, int? shown) => Assert.Equal(
        shown,
        MemoryTable.Read(SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1), SampleMemoryTable.Module(1, 8192, 0x1A, (ushort)rated, realSpeed: (ushort)used))).Speed);

    [Fact]
    public void SolderedMemoryIsNeverAMissingModule()
    {
        var memory = MemoryTable.Read(SampleMemoryTable.Of(
            SampleMemoryTable.Bank(1), SampleMemoryTable.Module(1, 16384, 0x23, 6400, realSpeed: 6400, shape: 0x0D), SampleMemoryTable.Empty(1)));
        Assert.Null(memory.Modules);
        Assert.Equal(CheckResult.Unknown, Assert.Single(PcChecks.Of(Of(memory)), check => check.Kind == CheckKind.MemoryModules).Result);
    }

    [AvaloniaFact]
    public void NothingToReportIsOnlySaidWhenEverythingWasChecked()
    {
        Texts.Current.Use("en");
        var fine = new PcCheck(CheckKind.Update, CheckResult.Good);
        var unknown = new PcCheck(CheckKind.Antivirus, CheckResult.Unknown);
        var watch = new PcCheck(CheckKind.Restart, CheckResult.Watch, AlertLevel.Watch);
        Assert.Equal("Nothing to report", CheckText.Headline([fine]));
        Assert.Equal("Nothing to report in what was checked", CheckText.Headline([fine, unknown]));
        Assert.Equal("1 thing to look at", CheckText.Headline([fine, unknown, watch]));
        Assert.Equal("2 things to look at", CheckText.Headline([watch, watch]));
    }

    [Theory]
    [InlineData("Casque de Camille", true)]
    [InlineData("casque de CAMILLE", true)]
    [InlineData("Bluetooth headset", false)]
    public void ANameThatHoldsTheUserIsFound(string text, bool isPrivate) => Assert.Equal(isPrivate, PrivateName.IsIn(text, "Camille", "PC", ""));

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("fr")]
    public void EveryPointHasItsTexts(string language)
    {
        Texts.Current.Use(language);
        Assert.All(new[] { ExamplePc.GamingTower, ExamplePc.Laptop, ExamplePc.OldTower }, pc =>
        {
            var analysis = Of(pc.Parts);
            Assert.All(PcChecks.Of(analysis).Select(check => new CheckRow(check, analysis, new SamplePages())), row => Assert.All(
                new[] { row.Name, row.Finding, row.Why, row.Todo }, text => Assert.DoesNotContain("check.", text, StringComparison.Ordinal)));
        });
        Texts.Current.Use("en");
    }

    private static ComponentsAnalysis Of(params PcPart[] parts) => new(new DateTimeOffset(2026, 3, 14, 15, 42, 0, TimeSpan.Zero), parts);

    private static WindowsPart Windows(string? edition, string build) => new() { EditionId = edition, Build = build };

    private static ScreensPart Screen(double used, double? best) =>
        new([new PcScreen { Name = "Sample", Width = 1920, Height = 1080, Hertz = used, BestHertz = best }]);

    private static DrivesPart WindowsOn(DriveKind kind) =>
        new([new PhysicalDrive { Kind = DriveKind.HardDisk }, new PhysicalDrive { Kind = kind, HoldsWindows = true }]);

    private static DrivesPart Healths(params DriveHealth[] healths) => new([.. healths.Select(health => new PhysicalDrive { Health = health })]);

    private static CablePart Cable(long? speed) => new() { IsPlugged = true, BitsPerSecond = speed };

    private static PowerPart Power(bool? isPluggedIn, bool? saves) => new() { IsPluggedIn = isPluggedIn, SavesEnergy = saves };
}
