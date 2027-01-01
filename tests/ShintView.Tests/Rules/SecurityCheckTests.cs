using System.Globalization;
using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Hardware;
using ShintView.Core.Languages;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class SecurityCheckTests
{
    private static readonly DateOnly Today = new(2026, 3, 14);

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(null, null)]
    [InlineData(2, null)]
    [InlineData(-1, null)]
    public void OnlyZeroAndOneSayWhetherASettingIsOn(int? value, bool? isOn) => Assert.Equal(isOn, SecuritySettings.IsOn(value));

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(0, null)]
    [InlineData(3, null)]
    [InlineData(5, null)]
    [InlineData(99, null)]
    [InlineData(null, null)]
    public void ADiskBeingEncryptedOrHiddenByWindowsIsNotJudged(int? protection, bool? isEncrypted) =>
        Assert.Equal(isEncrypted, SecuritySettings.IsEncrypted(protection));

    [Theory]
    [InlineData(1, 5, true)]
    [InlineData(1, 2, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 5, false)]
    [InlineData(0, null, false)]
    [InlineData(1, null, null)]
    [InlineData(null, 5, null)]
    [InlineData(1, 6, null)]
    [InlineData(7, 5, null)]
    public void AControlThatNeverAsksIsNotGood(int? isOn, int? way, bool? asks) => Assert.Equal(asks, SecuritySettings.AsksBeforeChanges(isOn, way));

    [Theory]
    [InlineData(null, 1, false)]
    [InlineData(null, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, true)]
    [InlineData(null, null, null)]
    [InlineData(null, 4, null)]
    [InlineData(4, 1, null)]
    public void TheRuleOfTheCompanyWins(int? rule, int? setting, bool? accepts) => Assert.Equal(accepts, SecuritySettings.AcceptsRemoteDesktop(rule, setting));

    [Theory]
    [InlineData(new[] { 1, 2 }, true)]
    [InlineData(new[] { 1 }, false)]
    [InlineData(new[] { 0 }, false)]
    [InlineData(new int[0], false)]
    [InlineData(null, null)]
    public void MemoryIntegrityIsOneServiceAmongOthers(int[]? services, bool? isProtected) => Assert.Equal(isProtected, SecuritySettings.ProtectsMemory(services));

    [Theory]
    [InlineData(2u, SecurityChip.Current)]
    [InlineData(1u, SecurityChip.Old)]
    [InlineData(0u, null)]
    [InlineData(3u, null)]
    public void AnUnexpectedChipIsNotJudged(uint version, SecurityChip? chip) => Assert.Equal(chip, SecuritySettings.ChipOf(version));

    [Fact]
    public void TheNameIsTheOneOfTheAntivirusThatWorks()
    {
        SecurityProduct defender = new("Microsoft Defender Antivirus", false);
        SecurityProduct avast = new("Avast Antivirus", true);
        Assert.Equal("Avast Antivirus", ProtectionPart.NameOf([defender, avast], true));
        Assert.Equal("Avast Antivirus", ProtectionPart.NameOf([defender, avast], false));
        Assert.Equal("Microsoft Defender Antivirus", ProtectionPart.NameOf([defender], false));
        Assert.Null(ProtectionPart.NameOf([defender], true));
        Assert.Null(ProtectionPart.NameOf([new(null, true), new(" ", true)], true));
        Assert.Null(ProtectionPart.NameOf([], null));
    }

    [AvaloniaTheory]
    [InlineData("2026-03-11", 0, "2026-03-14", CheckResult.Good, "Last one installed on 11 Mar 2026. Windows knows of no other one waiting.")]
    [InlineData("2026-01-13", 0, "2026-03-14", CheckResult.Good, "Last one installed on 13 Jan 2026. Windows knows of no other one waiting.")]
    [InlineData("2026-01-12", 0, "2026-03-14", CheckResult.Watch, "Last one installed on 12 Jan 2026, 61 days before this analysis.")]
    [InlineData("2026-01-12", null, null, CheckResult.Watch, "Last one installed on 12 Jan 2026, 61 days before this analysis.")]
    [InlineData("2026-03-11", 1, "2026-03-14", CheckResult.Watch, "1 update is waiting to be installed. Last one installed on 11 Mar 2026.")]
    [InlineData("2026-03-11", 3, null, CheckResult.Watch, "3 updates are waiting to be installed. Last one installed on 11 Mar 2026.")]
    [InlineData(null, 3, "2026-03-14", CheckResult.Watch, "3 updates are waiting to be installed.")]
    [InlineData("2026-03-11", null, null, CheckResult.Unknown, "Last one installed on 11 Mar 2026. Windows does not say whether others are waiting.")]
    [InlineData("2026-03-11", 0, null, CheckResult.Unknown, "Last one installed on 11 Mar 2026. Windows does not say whether others are waiting.")]
    [InlineData("2026-03-11", 0, "2026-02-11", CheckResult.Unknown, "Last one installed on 11 Mar 2026. Windows does not say whether others are waiting.")]
    [InlineData("2026-03-11", 0, "2026-09-01", CheckResult.Unknown, "Last one installed on 11 Mar 2026. Windows does not say whether others are waiting.")]
    [InlineData("2026-03-11", -1, "2026-03-14", CheckResult.Unknown, "Last one installed on 11 Mar 2026. Windows does not say whether others are waiting.")]
    [InlineData(null, 0, "2026-03-14", CheckResult.Unknown, "Windows does not give this information.")]
    [InlineData("2026-09-01", 0, "2026-03-14", CheckResult.Unknown, "Windows does not give this information.")]
    public void UpdatesAreOnlyGoodWhenWindowsIsSureOfBoth(string? last, int? waiting, string? searched, CheckResult result, string finding)
    {
        Texts.Current.Use("en");
        var analysis = Of(
            new InstalledUpdatesPart(Day(last)),
            waiting is { } count ? new WaitingUpdatesPart(count, Day(searched)) : new WindowsPart());
        var check = Assert.Single(PcChecks.Of(analysis), check => check.Kind == CheckKind.WindowsUpdates);
        Assert.Equal(result, check.Result);
        Assert.Equal(finding, CheckText.FindingOf(check, analysis).Replace('\u00A0', ' '));
    }

    [Theory]
    [InlineData("2027-10-12", CheckResult.Good)]
    [InlineData("2027-10-13", CheckResult.Watch)]
    public void TheLastDayOfAVersionIsStillGood(string day, CheckResult result)
    {
        var analysis = new ComponentsAnalysis(
            new DateTimeOffset(Day(day)!.Value, new TimeOnly(12, 0), TimeSpan.Zero), [new WindowsPart { EditionId = "Core", Build = "26200.1" }]);
        Assert.Equal(result, Assert.Single(PcChecks.Of(analysis), check => check.Kind == CheckKind.WindowsVersion).Result);
    }

    [AvaloniaTheory]
    [InlineData("en", "12 Oct 2027", "recovery key")]
    [InlineData("fr", "12 oct. 2027", "clé de secours")]
    public void DangerousAdviceAlwaysComesWithItsWarning(string language, string extended, string key)
    {
        Texts.Current.Use(language);
        var analysis = Of(
            new WindowsPart { EditionId = "Core", Build = "19045.5247" },
            new SecurityPart { IsEncrypted = false, StartsSafely = false, Chip = SecurityChip.Missing });
        Assert.Contains(extended, Todo(CheckKind.WindowsVersion).Replace('\u00A0', ' '), StringComparison.Ordinal);
        Assert.All((CheckKind[])[CheckKind.Encryption, CheckKind.SecureBoot, CheckKind.SecurityChip], kind =>
        {
            Assert.Contains(key, Todo(kind), StringComparison.Ordinal);
            Assert.Contains(language == "en" ? "copy your important files" : "copiez vos fichiers importants", Todo(kind), StringComparison.OrdinalIgnoreCase);
        });
        Texts.Current.Use("en");

        string Todo(CheckKind kind) => CheckText.TodoOf(Assert.Single(PcChecks.Of(analysis), check => check.Kind == kind), analysis);
    }

    [AvaloniaFact]
    public void AnUncheckedPointSendsToWindowsAndNeverSaysThatNothingIsToDo()
    {
        Texts.Current.Use("en");
        var analysis = Of(new RestartPart(TimeSpan.FromDays(1)));
        var rows = PcChecks.Of(analysis).Where(check => PcChecks.IsAboutSecurity(check.Kind)).Select(check => new CheckRow(check, analysis, new SamplePages())).ToArray();
        Assert.Equal(11, rows.Length);
        Assert.All(rows, row =>
        {
            Assert.Equal(CheckResult.Unknown, row.Result);
            Assert.True(row.HasPage);
            Assert.Equal("You can look for yourself in Windows, with the button below.", row.Todo);
        });
    }

    [Theory]
    [InlineData("en", "is secure|is safe|no virus|is protected|everything is fine")]
    [InlineData("fr", "est sécurisé|est protégé|aucun virus|pas de virus|sans virus|tout va bien")]
    public void ShintViewNeverPromisesThatThePcIsSafe(string language, string promises)
    {
        var texts = Localizer.Load(language);
        Assert.All(promises.Split('|'), promise => Assert.DoesNotContain(
            texts.Where(text => text.Key.StartsWith("check.", StringComparison.Ordinal) || text.Key.StartsWith("components.", StringComparison.Ordinal)),
            text => text.Value.Contains(promise, StringComparison.OrdinalIgnoreCase)));
    }

    private static DateOnly? Day(string? text) => text is null ? null : DateOnly.Parse(text, CultureInfo.InvariantCulture);

    private static ComponentsAnalysis Of(params PcPart[] parts) => new(new DateTimeOffset(Today, new TimeOnly(15, 42), TimeSpan.Zero), parts);
}
