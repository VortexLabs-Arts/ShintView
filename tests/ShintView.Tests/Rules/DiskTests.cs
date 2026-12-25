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
    public void WindowsAndProgramsAreLocked(string path) => Assert.True(KnownFolders.IsLocked(path));

    [Theory]
    [InlineData(@"C:\Users\Camille\Videos")]
    [InlineData(@"C:\Windows.old.zip")]
    [InlineData(@"C:\Backup\Windows")]
    public void PersonalFilesAreNotLocked(string path) => Assert.False(KnownFolders.IsLocked(path));

    private static bool Overlap(TileBounds first, TileBounds second) =>
        first.X < second.Right - 0.01 && second.X < first.Right - 0.01
        && first.Y < second.Bottom - 0.01 && second.Y < first.Bottom - 0.01;
}
