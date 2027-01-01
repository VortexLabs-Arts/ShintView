using ShintView.Core.Disk;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Tests.Rules;

public sealed class ApplicationVersionsTests
{
    [Theory]
    [InlineData("Blender 4.5", "4.5.0", "Blender 4.2", "4.2.1")]
    [InlineData("Mozilla Firefox (x64 fr)", "133.0", "Mozilla Firefox (x86 en-US)", "128.5.0")]
    [InlineData("7-Zip 24.09 (x64)", "24.09", "7-Zip 19.00", "19.00")]
    [InlineData("Ollama version 0.5.7", "0.5.7", "Ollama version 0.3.1", "0.3.1")]
    [InlineData("Discord", "1.0.9184", "Discord", "1.0.9001")]
    public void TwoVersionsInTwoFoldersAreFound(string name, string version, string otherName, string otherVersion)
    {
        var (one, other) = (App("1", name, version, @"C:\One"), App("2", otherName, otherVersion, @"D:\Other"));
        Assert.Equal([other], ApplicationVersions.OthersOf(one, [one, other]));
        Assert.Equal([one], ApplicationVersions.OthersOf(other, [one, other]));
    }

    [Theory]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.38.33135", "14.38.33135", "Microsoft Visual C++ 2015-2022 Redistributable (x86) - 14.38.33135", "14.38.33135")]
    [InlineData("Microsoft .NET Runtime - 8.0.11 (x64)", "8.0.11", "Microsoft .NET Runtime - 9.0.1 (x64)", "9.0.1")]
    [InlineData("Python 3.11.9 (64-bit)", "3.11.9", "Python 3.12.4 (64-bit)", "3.12.4")]
    [InlineData("Java 8 Update 401", "8.0.4010.10", "Java 8 Update 381", "8.0.3810.9")]
    [InlineData("Windows SDK 10.0.22621", "10.0.22621", "Windows SDK 10.0.26100", "10.0.26100")]
    [InlineData("Baldur's Gate 2", "2.0", "Baldur's Gate 3", "3.0")]
    [InlineData("Office 2019", "16.0", "Office 2021", "16.1")]
    public void VersionsMadeToStayTogetherAndOtherGamesAreNotDuplicates(string name, string version, string otherName, string otherVersion) =>
        Assert.Empty(ApplicationVersions.Groups([App("1", name, version, @"C:\One"), App("2", otherName, otherVersion, @"D:\Other")]));

    [Fact]
    public void WithoutAVersionAFolderAndTheSamePublisherNothingIsSaid()
    {
        var one = App("1", "App", "1.0", @"C:\One");
        Assert.Empty(ApplicationVersions.Groups([one, App("2", "App", "2.0", @"c:\one")]));
        Assert.Empty(ApplicationVersions.Groups([one, App("2", "App", "2.0", @"C:\One\Inside")]));
        Assert.Empty(ApplicationVersions.Groups([one, App("2", "App", "2.0", "Publisher")]));
        Assert.Empty(ApplicationVersions.Groups([one, App("2", "App", null, @"D:\Other")]));
        Assert.Empty(ApplicationVersions.Groups([one, App("2", "App", "2.0", @"D:\Other") with { Publisher = "Someone else" }]));
        Assert.Empty(ApplicationVersions.Groups([one with { Publisher = null }, App("2", "App", "2.0", @"D:\Other") with { Publisher = null }]));
    }

    [Fact]
    public void AFileBelongsToTheClosestApplicationAndNeverToASharedFolder()
    {
        var steam = App("1", "Steam", "1", @"C:\Program Files (x86)\Steam");
        var game = App("2", "Game", "1", @"C:\Program Files (x86)\Steam\steamapps\common\Game");
        var wide = App("3", "Wide", "1", @"C:\Program Files");
        var downloads = App("4", "Careless", "1", @"C:\Users\Camille\Downloads");
        FoundItem[] all = [steam, game, wide, downloads];
        Assert.Equal(game, ApplicationVersions.OwnerOf(@"C:\Program Files (x86)\Steam\steamapps\common\Game\game.exe", all));
        Assert.Equal(steam, ApplicationVersions.OwnerOf(@"c:\program files (x86)\steam\steam.exe", all));
        Assert.Null(ApplicationVersions.OwnerOf(@"C:\Program Files\Other\other.exe", all));
        Assert.Null(ApplicationVersions.OwnerOf(@"C:\Users\Camille\Downloads\setup.exe", all));
        Assert.Null(ApplicationVersions.OwnerOf("System", all));
    }

    [Theory]
    [InlineData(@"C:\", true)]
    [InlineData(@"C:\Program Files", true)]
    [InlineData(@"C:\Program Files\Common Files", true)]
    [InlineData(@"C:\Users", true)]
    [InlineData(@"C:\Users\Camille", true)]
    [InlineData(@"C:\Users\Camille\Documents", true)]
    [InlineData(@"C:\Users\Camille\AppData\Local", true)]
    [InlineData(@"C:\Users\Camille\AppData\Local\Programs", true)]
    [InlineData(@"C:\Users\Camille\AppData\Local\Temp", true)]
    [InlineData(@"C:\Users\Camille\AppData\Local\ShintView", false)]
    [InlineData(@"C:\Program Files\Blender", false)]
    [InlineData(@"D:\Games", false)]
    public void ASharedFolderIsKnown(string folder, bool isShared) => Assert.Equal(isShared, KnownFolders.IsShared(folder));

    private static FoundItem App(string id, string name, string? version, string folder) =>
        new(name, folder, 1, null, FileCategory.Applications) { ApplicationId = id, Publisher = "Publisher", Version = version };
}
