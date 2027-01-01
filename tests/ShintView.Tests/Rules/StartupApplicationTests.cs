using ShintView.Core.Programs;

namespace ShintView.Tests.Rules;

public sealed class StartupApplicationTests
{
    private const string Windows = @"C:\Windows";
    private const string Player = @"C:\Program Files\Player\player.exe";

    [Theory]
    [InlineData("Uninstall Player", @"C:\Program Files\Player\setup.exe", "")]
    [InlineData("Désinstaller Player", @"C:\Program Files\Player\setup.exe", "")]
    [InlineData("Player setup", @"C:\Program Files\Player\unins000.exe", "")]
    [InlineData("Player setup", @"C:\Program Files\Player\setup.exe", "/uninstall")]
    [InlineData("Player Help", @"C:\Program Files\Player\help.exe", "")]
    [InlineData("Aide de Player", @"C:\Program Files\Player\viewer.exe", "")]
    [InlineData("Player online", @"C:\Program Files\Browser\browser.exe", "https://player.example/")]
    [InlineData("Player online", @"C:\Program Files\Browser\browser.exe", "--profile-directory=Default --app-id=abcdef")]
    [InlineData("Character Map", @"C:\Windows\System32\charmap.exe", "")]
    [InlineData("Windows Media Player Legacy", @"C:\Program Files (x86)\Windows Media Player\wmplayer.exe", "")]
    [InlineData("ShintView", @"C:\Users\Camille\AppData\Local\ShintView\current\ShintView.exe", "")]
    public void WhatIsNotAnApplicationToStartIsLeftOut(string name, string program, string arguments) =>
        Assert.Empty(Offer([App(name, program) with { Arguments = arguments }]));

    [Theory]
    [InlineData("Helper of players", Player)]
    [InlineData("Player", @"C:\WindowsGames\player.exe")]
    public void AnApplicationWithACloseNameIsKept(string name, string program) => Assert.Single(Offer([App(name, program)]));

    [Fact]
    public void AnApplicationAppearsOnce()
    {
        var offered = Offer(
        [
            App("Player without sound", Player) with { Arguments = "--mute" },
            App("Player", Player) with { Shortcut = "of everyone" },
            App("Player", Player.ToUpperInvariant()) with { Shortcut = "mine" },
            App("Player", @"C:\Program Files (x86)\Player\player.exe"),
        ]);
        Assert.Equal("mine", Assert.Single(offered).Shortcut);
    }

    [Fact]
    public void TwoToolsOnTheSameEngineAreBothOffered() => Assert.Equal(
        ["Chess", "Draughts"],
        Offer([App("Draughts", Player) with { Arguments = "draughts.jar" }, App("Chess", Player) with { Arguments = "chess.jar" }]).Select(app => app.Name));

    [Theory]
    [InlineData("Player", null)]
    [InlineData("Media centre", @"c:\program files\player\PLAYER.EXE")]
    public void WhatIsAlreadyInTheListIsLeftOutEvenDisabled(string name, string? program) =>
        Assert.Empty(StartupApplications.Offer([App("Player", Player)], [new("one", name, null, false) { ProgramId = program }], Windows));

    [Theory]
    [InlineData("""<requestedExecutionLevel level="requireAdministrator" uiAccess="false"/>""", true)]
    [InlineData("""<ms:requestedExecutionLevel uiAccess='false' level='highestAvailable'/>""", true)]
    [InlineData("""<requestedExecutionLevel level="asInvoker" uiAccess="false"/>""", false)]
    [InlineData("""<!-- <requestedExecutionLevel level="requireAdministrator" /> --><requestedExecutionLevel level="asInvoker" />""", false)]
    [InlineData("", false)]
    public void TheManifestSaysWhoNeedsAnAdministrator(string manifest, bool isNeeded) =>
        Assert.Equal(isNeeded, ProgramManifest.AsksForAdministrator(manifest));

    private static IReadOnlyList<StartupApplication> Offer(StartupApplication[] found) => StartupApplications.Offer(found, [], Windows);

    private static StartupApplication App(string name, string program) => new($"{name}.lnk", name, program, "Contoso");
}
