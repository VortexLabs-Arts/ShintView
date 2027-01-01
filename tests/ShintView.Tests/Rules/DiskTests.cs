using ShintView.Core.Disk;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class DiskTests
{
    [Fact]
    public void AFolderIsTheSumOfItsContent() => Assert.All(
        Enumerable.Range(0, SampleDisk.Tree.Count).Where(SampleDisk.Tree.IsFolder),
        node => Assert.Equal(SampleDisk.Tree.Size(node), SampleDisk.Tree.Children(node).ToArray().Sum(SampleDisk.Tree.Size)));

    [Fact]
    public void ContentIsSortedFromBiggestToSmallest()
    {
        var sizes = SampleDisk.Tree.Children(DiskTree.Root).ToArray().Select(SampleDisk.Tree.Size).ToArray();
        Assert.Equal(sizes.OrderDescending(), sizes);
    }

    [Fact]
    public void AFolderTakesTheCategoryThatWeighsTheMost()
    {
        var disk = new DiskTreeBuilder(@"C:\");
        var folder = disk.AddFolder(DiskTree.Root, "Mix", default);
        disk.AddFile(folder, "a.jpg", 60, default, FileCategory.Images);
        disk.AddFile(folder, "b.mp4", 50, default, FileCategory.Videos);
        disk.AddFile(disk.AddFolder(folder, "More", default), "c.mp4", 20, default, FileCategory.Videos);
        Assert.Equal(FileCategory.Videos, disk.Build().Category(folder));
    }

    [Fact]
    public void PathsAreWrittenLikeWindows()
    {
        var node = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos");
        Assert.Equal(@"C:\Users\Camille\Videos", SampleDisk.Tree.FullPath(node));
        Assert.Equal(@"C:\Users\Camille", SampleDisk.Tree.FolderPath(node));
        Assert.Equal(@"C:\", SampleDisk.Tree.FullPath(DiskTree.Root));
    }

    [Fact]
    public void AnElementIsFoundByItsPath()
    {
        Assert.Equal(DiskTree.Root, SampleDisk.Tree.Find(@"C:\"));
        Assert.Equal(SampleDisk.Find(SampleDisk.Tree, "Users", "Camille"), SampleDisk.Tree.Find(@"c:\users\CAMILLE\"));
        Assert.Null(SampleDisk.Tree.Find(@"C:\Nothing"));
        Assert.Null(SampleDisk.Tree.Find(@"D:\Users"));
    }

    [Fact]
    public void RemovingAFolderLightensEverythingAboveAndKeepsTheOrder()
    {
        var tree = SampleDisk.Build();
        var users = SampleDisk.Find(tree, "Users");
        var home = SampleDisk.Find(tree, "Users", "Camille");
        var videos = SampleDisk.Find(tree, "Users", "Camille", "Videos");
        var (whole, removed) = (tree.Size(DiskTree.Root), tree.Size(videos));
        tree.Remove(videos);
        tree.Remove(videos);
        Assert.Equal(whole - removed, tree.Size(DiskTree.Root));
        Assert.DoesNotContain(videos, tree.Children(home).ToArray());
        foreach (var folder in new[] { DiskTree.Root, users, home })
        {
            var sizes = tree.Children(folder).ToArray().Select(tree.Size).ToArray();
            Assert.Equal(sizes.OrderDescending(), sizes);
            Assert.Equal(sizes.Sum(), tree.Size(folder));
        }

        Assert.DoesNotContain(DiskFinder.Largest(tree), item => item.Location.Contains("Videos", StringComparison.Ordinal));
    }

    [Fact]
    public void AFileWithSeveralNamesCountsOnceAlwaysAtTheSamePlace()
    {
        foreach (var isReversed in new[] { false, true })
        {
            var disk = new DiskTreeBuilder(@"C:\");
            var folders = new[] { "WinSxS", "System32" };
            var names = (isReversed ? folders.Reverse() : folders)
                .Select(name => disk.AddFile(disk.AddFolder(DiskTree.Root, name, default), "a.dll", 100, default, FileCategory.System))
                .ToArray();
            disk.CountOnce(names);
            var tree = disk.Build();
            Assert.Equal(100, tree.Size(DiskTree.Root));
            Assert.Equal(100, tree.Size(tree.Find(@"C:\System32")!.Value));
            Assert.True(tree.Is(tree.Find(@"C:\WinSxS\a.dll")!.Value, NodeKinds.Link));
        }
    }

    [Theory]
    [InlineData(@"Users\Me\film.MKV", FileCategory.Videos)]
    [InlineData(@"Users\Me\photo.heic", FileCategory.Images)]
    [InlineData(@"Users\Me\noextension", FileCategory.Other)]
    [InlineData(@"Users\Me\setup.exe", FileCategory.Applications)]
    [InlineData(@"Users\Me\Windows\film.mkv", FileCategory.Videos)]
    [InlineData(@"Windows\Media\film.mkv", FileCategory.System)]
    [InlineData(@"Program Files\Tool\help.pdf", FileCategory.Applications)]
    [InlineData(@"Program Files (x86)\Steam\steamapps\common\Game\intro.mp4", FileCategory.Games)]
    [InlineData(@"Games\SteamLibrary\steamapps\common\Game\data.bin", FileCategory.Games)]
    public void AFileIsClassifiedByItsPlaceThenByItsExtension(string path, FileCategory expected)
    {
        var parts = path.Split('\\');
        FileCategory? folder = null;
        for (var index = 0; index < parts.Length - 1; index++)
        {
            folder = FileClassifier.OfFolder(parts[index], folder, isAtRoot: index == 0);
        }

        Assert.Equal(expected, FileClassifier.OfFile(parts[^1], folder));
    }

    [Fact]
    public void WhatHasGrownIsNamedPreciselyAndSurvivesAFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            var before = Build(1000, 500, 0);
            ScanMemory.Save(path, before, SamplePc.Now, CancellationToken.None);
            Assert.DoesNotContain("Users", File.ReadAllText(path), StringComparison.Ordinal);
            var past = ScanMemory.Load(path)!;
            Assert.Equal(SamplePc.Now.ToUniversalTime(), past.Time);
            Assert.Empty(ScanMemory.Grown(before, past));
            Assert.False(ScanMemory.IsWorthReplacing(past, past.Time.AddMinutes(59)));
            Assert.True(ScanMemory.IsWorthReplacing(past, past.Time.AddHours(1)));

            var after = Build(1000, 900, 300);
            Assert.Equal(
                [(@"C:\Users\film.mp4", 400L << 20), (@"C:\Users\New", 300L << 20)],
                ScanMemory.Grown(after, past).Select(item => (after.FullPath(item.Node), item.Growth)));

            File.WriteAllText(path, "damaged");
            Assert.Null(ScanMemory.Load(path));
        }
        finally
        {
            File.Delete(path);
        }

        static DiskTree Build(int still, int growing, int added)
        {
            var disk = new DiskTreeBuilder(@"C:\");
            var users = disk.AddFolder(DiskTree.Root, "Users", default);
            disk.AddFile(users, "still.zip", (long)still << 20, default, FileCategory.Archives);
            disk.AddFile(users, "film.mp4", (long)growing << 20, default, FileCategory.Videos);
            if (added > 0)
            {
                disk.AddFile(disk.AddFolder(users, "New", default), "a.bin", (long)added << 20, default, FileCategory.Other);
            }

            return disk.Build();
        }
    }

    [Fact]
    public void AFileCannotContainAnything()
    {
        var disk = new DiskTreeBuilder(@"C:\");
        var file = disk.AddFile(DiskTree.Root, "a.txt", 1, default, FileCategory.Documents);
        Assert.Throws<ArgumentOutOfRangeException>(() => disk.AddFolder(file, "b", default));
    }

    [Theory]
    [InlineData(640, 480)]
    [InlineData(300, 700)]
    [InlineData(24, 24)]
    public void TilesStayInsideTheMapAndDoNotOverlap(double width, double height)
    {
        var tiles = TreemapLayout.Arrange(SampleDisk.Tree, DiskTree.Root, width, height, TreemapOptions.Default);
        Assert.All(tiles, tile => Assert.True(
            tile.Bounds is { X: >= 0, Y: >= 0 } && tile.Bounds.Right <= width + 0.01 && tile.Bounds.Bottom <= height + 0.01));
        var leaves = tiles.Where(tile => tile.Kind != TileKind.OpenFolder).ToArray();
        for (var first = 0; first < leaves.Length; first++)
        {
            for (var second = first + 1; second < leaves.Length; second++)
            {
                Assert.False(Overlap(leaves[first].Bounds, leaves[second].Bounds));
            }
        }
    }

    [Fact]
    public void AreasFollowSizes()
    {
        var disk = new DiskTreeBuilder(@"C:\");
        disk.AddFile(DiskTree.Root, "big", 300, default, FileCategory.Other);
        disk.AddFile(DiskTree.Root, "small", 100, default, FileCategory.Other);
        var tiles = TreemapLayout.Arrange(disk.Build(), DiskTree.Root, 400, 400, TreemapOptions.Default with { Gap = 0 });
        Assert.Equal(3, tiles[0].Bounds.Area / tiles[1].Bounds.Area, 3);
    }

    [Fact]
    public void TinyFilesAreGroupedInOneTile()
    {
        var disk = new DiskTreeBuilder(@"C:\");
        disk.AddFile(DiskTree.Root, "big", 1_000_000, default, FileCategory.Other);
        for (var index = 0; index < 5000; index++)
        {
            disk.AddFile(DiskTree.Root, $"{index}", 100, default, FileCategory.Other);
        }

        var tiles = TreemapLayout.Arrange(disk.Build(), DiskTree.Root, 400, 400, TreemapOptions.Default);
        Assert.Equal([TileKind.Item, TileKind.SmallItems], tiles.Select(tile => tile.Kind));
        Assert.Equal(5000, tiles[1].ItemCount);
    }

    [Fact]
    public void AFolderThatHoldsMostlyOneFolderBecomesOneFrame()
    {
        var tiles = TreemapLayout.Arrange(SampleDisk.Tree, DiskTree.Root, 740, 540, TreemapOptions.Default);
        var frame = tiles.Single(tile => tile.Kind == TileKind.OpenFolder && SampleDisk.Tree.Name(tile.Node) == "Program Files (x86)");
        Assert.Equal(@"C:\Program Files (x86)\Steam\steamapps\common", SampleDisk.Tree.FullPath(frame.Last));
        Assert.DoesNotContain(tiles, tile => SampleDisk.Tree.Name(tile.Node) is "Steam" or "steamapps" or "common");
        Assert.Contains(tiles, tile => SampleDisk.Tree.Name(tile.Node) == "Baldurs Gate 3");
    }

    [Fact]
    public void NothingIsLostWhenFoldersBecomeOneFrame()
    {
        var disk = new DiskTreeBuilder(@"C:\");
        var outer = disk.AddFolder(DiskTree.Root, "Outer", default);
        disk.AddFile(outer, "beside", 60, default, FileCategory.Other);
        var inner = disk.AddFolder(outer, "Inner", default);
        disk.AddFile(inner, "first", 500, default, FileCategory.Other);
        disk.AddFile(inner, "second", 400, default, FileCategory.Other);
        var tree = disk.Build();
        var tiles = TreemapLayout.Arrange(tree, DiskTree.Root, 600, 600, TreemapOptions.Default);
        Assert.Equal(["Outer", "first", "second", "beside"], tiles.Select(tile => tree.Name(tile.Node)));
        Assert.Equal(960, tiles.Where(tile => tile.Kind != TileKind.OpenFolder).Sum(tile => tile.Size));
    }

    [Theory]
    [InlineData(300, 700)]
    [InlineData(740, 540)]
    [InlineData(1400, 900)]
    public void EveryTileHasRoomForItsNameAndEveryByteIsShown(double width, double height)
    {
        var tree = SampleDisk.Tree;
        var folders = Enumerable.Range(0, tree.Count).Where(node => tree.IsFolder(node) && tree.Size(node) > 0);
        Assert.All(folders, folder =>
        {
            var tiles = TreemapLayout.Arrange(tree, folder, width, height, TreemapOptions.Default);
            Assert.All(tiles, tile => Assert.True(tile.Bounds is { Width: >= 55.9, Height: >= 23.9 }, $"{tree.Name(tile.Node)}: {tile.Bounds}"));
            var seen = tiles.Where(tile => tile.Kind != TileKind.OpenFolder).Sum(tile => tile.Size);
            Assert.InRange((double)seen / tree.Size(folder), 0.99, 1);
        });
    }

    [Fact]
    public void TheMapOfAMillionFilesIsDrawnAtOnce()
    {
        var tree = SampleMillion.Tree;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var tiles = TreemapLayout.Arrange(tree, DiskTree.Root, 1400, 900, TreemapOptions.Default);
        TreemapLayout.Arrange(tree, SampleDisk.Find(tree, "Users", "Huge"), 1400, 900, TreemapOptions.Default);
        Assert.NotEmpty(tiles);
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AnEmptyDiskHasNoTile() => Assert.Empty(
        TreemapLayout.Arrange(new DiskTreeBuilder(@"C:\").Build(), DiskTree.Root, 400, 400, TreemapOptions.Default));

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"c:\windows\System32\a.dll")]
    [InlineData(@"C:\Program Files (x86)\Steam\game.pak")]
    [InlineData(@"C:\ProgramData\App")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\Users\Camille")]
    [InlineData(@"C:\pagefile.sys")]
    [InlineData(@"C:\$MFT")]
    [InlineData(@"C:\$Recycle.Bin\S-1-5\$R1.txt")]
    [InlineData(@"C:\Users\Camille\Videos")]
    [InlineData(@"C:\Users\Camille\AppData")]
    [InlineData(@"C:\Users\Camille\AppData\Local")]
    [InlineData(@"C:\Users\Camille\AppData\Local\Microsoft\Edge")]
    [InlineData(@"C:\Users\Camille\AppData\Roaming\microsoft\Windows")]
    [InlineData(@"C:\Users\Camille\ntuser.dat")]
    [InlineData(@"D:\SteamLibrary\SteamApps\common\Game")]
    [InlineData(@"D:\XboxGames\Game")]
    public void WindowsAndProgramsAreLocked(string path) => Assert.True(KnownFolders.IsLocked(path));

    [Theory]
    [InlineData(@"C:\Windows", DeletionAdvice.Keep)]
    [InlineData(@"C:\Windows\System32\a.dll", DeletionAdvice.Keep)]
    [InlineData(@"C:\Windows\SoftwareDistribution", DeletionAdvice.Keep)]
    [InlineData(@"C:\Program Files\Blender", DeletionAdvice.Keep)]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Game", DeletionAdvice.Keep)]
    [InlineData(@"C:\Users\Camille\Documents", DeletionAdvice.Keep)]
    [InlineData(@"C:\hiberfil.sys", DeletionAdvice.Keep)]
    [InlineData(@"C:\Windows\Temp", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"c:\windows\temp\log.txt", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"C:\Windows\SoftwareDistribution\Download\a", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"C:\Windows.old\Users", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"C:\Users\Camille\AppData\Local\Temp\setup", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"C:\Users\Camille\AppData\Local\Microsoft\Windows\INetCache", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"D:\$Recycle.Bin", DeletionAdvice.WindowsCanClean)]
    [InlineData(@"D:\Windows\Temp", DeletionAdvice.Keep)]
    [InlineData(@"D:\Windows.old", DeletionAdvice.Check)]
    [InlineData(@"C:\Windows.old.zip", DeletionAdvice.Check)]
    [InlineData(@"C:\Temp", DeletionAdvice.Check)]
    [InlineData(@"C:\Users\Camille\AppData\Local\Temporary", DeletionAdvice.Check)]
    [InlineData(@"C:\Users\Camille\AppData\Local\OldTool\cache.bin", DeletionAdvice.Check)]
    [InlineData(@"C:\Users\Camille\Downloads\setup.exe", DeletionAdvice.Check)]
    public void WhatCanBeDeletedHasThreeAnswersAndDoubtMeansCheck(string path, DeletionAdvice advice) =>
        Assert.Equal(advice, KnownFolders.AdviceFor(path));

    [Theory]
    [InlineData(@"C:\Users\Camille\Videos\Holidays")]
    [InlineData(@"C:\Windows.old.zip")]
    [InlineData(@"C:\Backup\Windows")]
    [InlineData(@"C:\Users\Camille\AppData\Local\OldTool\cache.bin")]
    [InlineData(@"C:\Users\Camille\AppData\Local\Microsoftish")]
    public void PersonalFilesAreNotLocked(string path) => Assert.False(KnownFolders.IsLocked(path));

    [Theory]
    [InlineData(@"C:\Games", @"c:\games", true)]
    [InlineData(@"C:\Games\One", @"C:\Games", true)]
    [InlineData(@"C:\Games and more", @"C:\Games", false)]
    [InlineData(@"C:\Games", @"C:\Games\One", false)]
    public void AFolderIsRecognizedInsideAnother(string path, string folder, bool expected) =>
        Assert.Equal(expected, FolderPath.IsSameOrInside(path, folder));

    private static bool Overlap(TileBounds first, TileBounds second) =>
        first.X < second.Right - 0.01 && second.X < first.Right - 0.01
        && first.Y < second.Bottom - 0.01 && second.Y < first.Bottom - 0.01;
}
