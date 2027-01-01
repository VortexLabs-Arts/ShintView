using ShintView.Core.Disk;

namespace ShintView.Tests.Rules;

public sealed class ProtectedPlacesTests
{
    private const string Home = @"C:\Users\Camille";

    private static readonly ProtectedPlaces Places = new(
        [
            new($@"{Home}\AppData\Local\ShintView", "ShintView", IsProven: true),
            new($@"{Home}\AppData\Roaming\Spotify", "Spotify", IsProven: false),
            new($@"{Home}\Downloads\Portable", "Portable", IsProven: true),
            new(@"D:\Games\One", "One", IsProven: false),
            new(@"D:\Games\Two", "Two", IsProven: false),
            new(@"D:\Games\Two\Extra", "Extra", IsProven: false),
            new(@"C:\Program Files\Blender", "Blender", IsProven: true),
            new($@"{Home}\Downloads", "Careless 1", IsProven: true),
            new($@"{Home}\Downloads\Old installers", "Careless 2", IsProven: false),
            new($@"{Home}\Documents", "Careless 3", IsProven: true),
            new(Home, "Careless 4", IsProven: true),
            new($@"{Home}\AppData\Local", "Careless 5", IsProven: true),
            new($@"{Home}\AppData\Local\Temp", "Careless 6", IsProven: true),
            new(@"C:\Users\Public\Documents", "Careless 7", IsProven: true),
            new(@"E:\", "Careless 8", IsProven: true),
            new(@"E:\My documents", "Careless 9", IsProven: true),
            new(@"E:\My documents\Work", "Careless 10", IsProven: false),
        ],
        [@"C:\Windows", @"F:\Closed\Tool"],
        [Home, $@"{Home}\AppData\Local", $@"{Home}\Downloads", $@"{Home}\Documents", @"E:\My documents"],
        [$@"{Home}\Downloads", $@"{Home}\Documents", @"E:\My documents"]);

    [Theory]
    [InlineData($@"{Home}\AppData\Local\ShintView", "ShintView")]
    [InlineData($@"{Home}\AppData\Local\ShintView\current\ShintView.exe", "ShintView")]
    [InlineData(@"c:\users\camille\appdata\local\shintview\CURRENT", "ShintView")]
    [InlineData($@"{Home}\AppData\Roaming\Spotify\Spotify.exe", "Spotify")]
    [InlineData($@"{Home}\Downloads\Portable\app.exe", "Portable")]
    [InlineData(@"D:\Games\Two\Extra\a.dat", "Extra")]
    [InlineData(@"D:\Games\Two", "Two")]
    [InlineData(@"D:\Games", null)]
    [InlineData(@"C:\Program Files\Blender\blender.exe", "Blender")]
    public void AnInstalledApplicationIsProtectedWithItsContentAndWhatHoldsIt(string path, string? application) =>
        Assert.Equal(new Protection(ProtectionKind.Application, application), Places.Of(path));

    [Theory]
    [InlineData($@"{Home}\Downloads\setup.exe")]
    [InlineData($@"{Home}\Downloads\Old installers")]
    [InlineData($@"{Home}\Downloads\Old installers\setup.exe")]
    [InlineData($@"{Home}\Documents\Letter.docx")]
    [InlineData($@"{Home}\AppData\Local\Forgotten\cache.dat")]
    [InlineData($@"{Home}\AppData\Local\Temp\a.tmp")]
    [InlineData($@"{Home}\AppData\Local\ShintView 2")]
    [InlineData(@"C:\Users\Public\Documents\a.txt")]
    [InlineData(@"E:\Films\film.mkv")]
    [InlineData(@"E:\My documents\Work\Letter.docx")]
    public void PersonalFilesStayFreeEvenWhenAnApplicationClaimsTooMuch(string path) => Assert.False(Places.IsLocked(path));

    [Theory]
    [InlineData(@"C:\avast! sandbox")]
    [InlineData(@"C:\avast! sandbox\S-1-5-21\r1\ShintView.exe")]
    [InlineData(@"D:\Avast! Sandbox")]
    public void TheSandboxOfAvastBelongsToTheAntivirus(string path)
    {
        Assert.Equal(ProtectionKind.Antivirus, Places.Of(path).Kind);
        Assert.True(KnownFolders.IsLocked(path));
    }

    [Theory]
    [InlineData(@"C:\Windows\explorer.exe")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"F:\Closed")]
    [InlineData(@"F:\Closed\Tool\a.dll")]
    [InlineData(Home)]
    [InlineData(@"E:\My documents")]
    public void TheOtherPlacesStayLocked(string path) => Assert.Equal(new Protection(ProtectionKind.Needed), Places.Of(path));
}
