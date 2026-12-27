using ShintView.Core.Programs;

namespace ShintView.Tests.Rules;

public sealed class ProgramLibraryTests
{
    private static readonly ProgramLibrary Library = ProgramLibrary.Shared;

    [Fact]
    public void AtLeastThreeHundredProgramsAreExplainedInBothLanguages()
    {
        Assert.InRange(Library.Programs.Count, 300, int.MaxValue);
        Assert.All(Library.Programs, program =>
        {
            Assert.NotEmpty(program.Files);
            Assert.All(program.Publishers, name => Assert.NotEmpty(name.Trim()));
            Assert.EndsWith(".", program.About.English, StringComparison.Ordinal);
            Assert.EndsWith(".", program.About.French, StringComparison.Ordinal);
            Assert.NotEqual(program.About.English, program.About.French);
            Assert.InRange(program.About.French.Length, 10, 160);
            Assert.True(program.Site is null || program.Site.Scheme == Uri.UriSchemeHttps);
        });
        var pairs = Library.Programs.SelectMany(program => program.Files.SelectMany(file => program.Publishers.Select(name => $"{file} {name}".ToUpperInvariant()))).ToArray();
        Assert.Equal(pairs.Length, pairs.Distinct().Count());
    }

    [Theory]
    [InlineData("discord.exe", "Discord Inc.", true)]
    [InlineData("Discord.exe", "Discord Inc.", true)]
    [InlineData("discord.exe", null, false)]
    [InlineData("discord.exe", "", false)]
    [InlineData("discord.exe", "Discordance", false)]
    [InlineData("discord.exe", "Not Discord Inc.", false)]
    [InlineData("discord (1).exe", "Discord Inc.", false)]
    [InlineData("svchost.exe", "Microsoft Corporation", true)]
    [InlineData("svchost.exe", "Micro Soft", false)]
    public void AProgramIsKnownByItsFileAndItsPublisher(string file, string? publisher, bool isKnown) =>
        Assert.Equal(isKnown, Library.Find(file, publisher) is not null);

    [Fact]
    public void AVpnIsNotAnAntivirus()
    {
        Assert.All(Library.Programs.Where(program => program.Caution == StartupCaution.Vpn), program => Assert.Empty(program.Brands));
        Assert.All(Library.Programs.Where(program => program.Brands.Count > 0), program => Assert.Equal(StartupCaution.Security, program.Caution));
        Assert.All(
            Library.Programs.Where(program => program.About.French.StartsWith("Un VPN", StringComparison.Ordinal) && !program.About.French.Contains("protection", StringComparison.Ordinal)),
            program => Assert.Equal(StartupCaution.Vpn, program.Caution));
    }

    [Fact]
    public void UsefulStartupProgramsCarryAWarning()
    {
        Assert.Equal(StartupCaution.Sync, Library.CautionOf("onedrive.exe", "Microsoft Corporation"));
        Assert.Equal(StartupCaution.Security, Library.CautionOf("securityhealthsystray.exe", "Microsoft Corporation"));
        Assert.Equal(StartupCaution.Vpn, Library.CautionOf("nordvpn.exe", "Nord Security s.r.o."));
        Assert.Equal(StartupCaution.Sound, Library.CautionOf("rtkauduservice64.exe", "Realtek Semiconductor"));
        Assert.Equal(StartupCaution.Device, Library.CautionOf("lghub.exe", "Logitech, Inc."));
        Assert.Equal(StartupCaution.None, Library.CautionOf("steam.exe", "Valve Corporation"));
    }
}
