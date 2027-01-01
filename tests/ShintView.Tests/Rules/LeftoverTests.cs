using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.Tests.Rules;

public sealed class LeftoverTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("shintview-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void OnlyTheExactNameIsALink()
    {
        Write("Blender/config.ini", "blender-launcher/a.txt", "Blender Foundation/a.txt", "My Blender/a.txt", "Blend/a.txt", "BLENDER 4/a.txt");
        Assert.Equal(["Blender"], Find(Application("Blender 4.5 (x64)", "Blender Foundation", "4.5.0")));
    }

    [Fact]
    public void TheSamePublisherIsNeverEnough()
    {
        Write("Mozilla/Firefox/a.txt", "Mozilla/Thunderbird/a.txt", "Mozilla/updates/a.txt", "Google/Chrome/a.txt", "Google/Drive/a.txt");
        Assert.Equal(["Mozilla/Firefox"], Find(Application("Mozilla Firefox (x64 fr)", "Mozilla")));
        Assert.Equal(["Google/Chrome"], Find(Application("Google Chrome", "Google LLC")));
        Assert.Empty(Find(Application("Google", "Google LLC"), "Google Drive"));
    }

    [Fact]
    public void AnotherVersionStillInstalledKeepsTheFolder()
    {
        Write("Blender/config.ini", "Google/Chrome/a.txt", "Spotify/a.txt");
        Assert.Empty(Find(Application("Blender 4.5", "Blender Foundation", "4.5.0"), "Blender 4.2"));
        Assert.Empty(Find(Application("Google Chrome", "Google LLC"), "Google Chrome Beta"));
        Assert.Empty(Find(Application("Spotify", "Spotify AB"), "SpotifyAB.SpotifyMusic"));
    }

    [Fact]
    public void ACommonOrTooShortNameIsADoubt()
    {
        Write("Cache/a.txt", "Settings/a.txt", "Go/a.txt", "2048/a.txt", "Acme/Tools/a.txt", "Python/a.txt");
        Assert.All(
            (string[])["Cache", "Settings", "Go", "2048", "Acme Tools"],
            name => Assert.Empty(Find(Application(name, "Acme"))));
        Assert.Empty(Find(Application("Python 3.13", "Python Software Foundation", "3.13")));
    }

    [Fact]
    public void WhatTheProtectionsRefuseIsNotShown()
    {
        Write("Discord/a.txt");
        Assert.Empty(LeftoverFinder.Find(Application("Discord", "Discord Inc."), [], [_root], _ => false));
    }

    [Fact]
    public void TheSizeAndTheSavedGamesAreTold()
    {
        Write("Quiet/cache.bin", "Hero/Saves/slot1.bin", "Notes/letter.docx", "LocalLow/Moon/data.bin");
        Assert.Equal((4L, false), Tell("Quiet"));
        Assert.Equal((4L, true), Tell("Hero"));
        Assert.Equal((4L, true), Tell("Notes"));
        var low = Assert.Single(LeftoverFinder.Find(Application("Moon", null), [], [Path.Combine(_root, "LocalLow")], _ => true));
        Assert.True(low.MayHoldFiles);

        (long, bool) Tell(string name)
        {
            var found = Assert.Single(LeftoverFinder.Find(Application(name, null), [], [_root], _ => true));
            return (found.Size, found.MayHoldFiles);
        }
    }

    [Fact]
    public void AMissingFolderIsNotAnError() =>
        Assert.Empty(LeftoverFinder.Find(Application("Discord", null), [], [Path.Combine(_root, "Nothing")], _ => true));

    private static FoundItem Application(string name, string? publisher, string? version = null) =>
        new(name, publisher ?? "", 0, null, FileCategory.Applications) { ApplicationId = name, Publisher = publisher, Version = version };

    private string[] Find(FoundItem application, params string[] others) =>
    [
        .. LeftoverFinder.Find(application, others, [_root], _ => true)
            .Select(leftover => Path.GetRelativePath(_root, leftover.Path).Replace('\\', '/')),
    ];

    private void Write(params string[] files)
    {
        foreach (var file in files.Select(file => Path.Combine(_root, file)))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "text");
        }
    }
}
