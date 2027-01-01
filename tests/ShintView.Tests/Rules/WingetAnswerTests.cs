using ShintView.Core.Programs;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class WingetAnswerTests
{
    private const string Line = "--------------------------------------------------------------------------------";

    [Theory]
    [InlineData("Name                    Id                   Version   Available", "2 upgrades available.")]
    [InlineData("Nom                     ID                   Version   Disponible", "2 mises à niveau disponibles.")]
    public void TheTableIsReadInEveryLanguage(string header, string end)
    {
        var search = WingetAnswer.ReadSearch(0, $"\r   - \r   \\ \r{header}\r\n{Line}\r\n"
            + "7-Zip 23.01 (x64)       7zip.7zip            23.01     24.09\r\n"
            + "Notepad++ (64-bit x64)  Notepad++.Notepad++  < 8.6.9   8.7.5\r\n"
            + $"{end}\r\n");
        Assert.Equal(SoftwareSearchResult.Done, search.Result);
        Assert.Equal(
            [new("7zip.7zip", "7-Zip 23.01 (x64)", "23.01", "24.09"), new("Notepad++.Notepad++", "Notepad++ (64-bit x64)", "< 8.6.9", "8.7.5")],
            search.Updates);
        Assert.Equal(0, search.Unreadable);
    }

    [Fact]
    public void ALineThatCannotBeTrustedIsCountedButNeverOffered()
    {
        var search = WingetAnswer.ReadSearch(0, $"{Line}\n"
            + "A very long name…  Some.Package  1.0  2.0\n"
            + "Cut package        Some.Packa…   1.0  2.0\n"
            + "Strange version    Some.Package  1.3 beta 2 (x64)  1.4\n"
            + "Option             Some.Package  1.0  --force\n"
            + "1 package(s) have version numbers that cannot be determined. Use --include-unknown to see all results.\n");
        Assert.Empty(search.Updates);
        Assert.Equal(4, search.Unreadable);
    }

    [Fact]
    public void NothingToUpdateIsNotAFailure()
    {
        Assert.Equal(SoftwareSearchResult.Done, WingetAnswer.ReadSearch(unchecked((int)0x8A150014), "No installed package found.").Result);
        Assert.Equal(SoftwareSearchResult.Done, WingetAnswer.ReadSearch(unchecked((int)0x8A15002B), "").Result);
        Assert.Equal(SoftwareSearchResult.Failed, WingetAnswer.ReadSearch(unchecked((int)0x8A15004B), "").Result);
    }

    [Theory]
    [InlineData(0u, SoftwareOutcome.Updated)]
    [InlineData(0x8A150011, SoftwareOutcome.NotGenuine)]
    [InlineData(0x8A15010C, SoftwareOutcome.Cancelled)]
    [InlineData(0x8A150041, SoftwareOutcome.AsksForLicense)]
    [InlineData(0x8A150109, SoftwareOutcome.AfterRestart)]
    [InlineData(1u, SoftwareOutcome.Failed)]
    public void EveryCodeHasASimpleMeaning(uint code, SoftwareOutcome outcome) =>
        Assert.Equal(outcome, WingetAnswer.ReadOutcome(unchecked((int)code)));

    [Fact]
    public void NoProtectionOfWingetIsEverTurnedOff()
    {
        var code = string.Concat(Repository.SourceFiles.Select(File.ReadAllText));
        Assert.All(
            (string[])["--ignore-security-hash", "--ignore-local-archive", "--force", "--accept-", "--override", "--custom", "--allow-reboot", "msstore"],
            option => Assert.DoesNotContain(option, code, StringComparison.OrdinalIgnoreCase));
    }
}
