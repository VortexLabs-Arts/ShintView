using System.Diagnostics;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class DiskOrderTests(ITestOutputHelper output)
{
    [Fact]
    public void AColumnStartsWithItsMostUsefulOrderThenTurnsAround()
    {
        var order = DiskOrder.BiggestFirst;
        Assert.Equal(new(DiskSort.Size, false), order.Press(DiskSort.Size));
        Assert.Equal(new(DiskSort.Date, true), order.Press(DiskSort.Date));
        Assert.Equal(new(DiskSort.Date, false), order.Press(DiskSort.Date).Press(DiskSort.Date));
        Assert.Equal(new(DiskSort.Name, false), order.Press(DiskSort.Name));
        Assert.Equal(order, order.Press(DiskSort.Name).Press(DiskSort.Size));
    }

    [Theory]
    [InlineData(DiskSort.Size, true, "Fichier 10, élan, Fichier 2, zoo")]
    [InlineData(DiskSort.Size, false, "zoo, Fichier 2, élan, Fichier 10")]
    [InlineData(DiskSort.Date, true, "zoo, élan, Fichier 2, Fichier 10")]
    [InlineData(DiskSort.Date, false, "Fichier 10, Fichier 2, élan, zoo")]
    [InlineData(DiskSort.Name, false, "élan, Fichier 2, Fichier 10, zoo")]
    [InlineData(DiskSort.Name, true, "zoo, Fichier 10, Fichier 2, élan")]
    public void AFolderIsSorted(DiskSort sort, bool isDescending, string expected)
    {
        var tree = Small();
        var folders = new SortedFolders(tree, new DiskOrder(sort, isDescending));
        folders.Sort([DiskTree.Root]);
        Assert.Equal(expected, string.Join(", ", folders.Children(DiskTree.Root).ToArray().Select(tree.Name)));

        var items = tree.Children(DiskTree.Root).ToArray().Select(node => DiskFinder.Describe(tree, node)).ToArray();
        Assert.Equal(expected, string.Join(", ", new DiskOrder(sort, isDescending).Of(items).Select(item => item.Name)));
    }

    [Fact]
    public void CopiesStayTogetherAndTheUnknownStaysLast()
    {
        FoundItem[] copies =
        [
            Item("b", 5, 1) with { Copy = new(1, 1, 2) }, Item("z", 5, 9) with { Copy = new(1, 2, 2) },
            Item("a", 3, 4) with { Copy = new(2, 1, 2) }, Item("c", 3, 2) with { Copy = new(2, 2, 2) },
        ];
        Assert.Equal(["a", "c", "b", "z"], new DiskOrder(DiskSort.Date, true).Of(copies).Select(item => item.Name));

        FoundItem[] programs = [Item("known", 5, 3), Item("undated", 9, 1) with { Modified = null }, Item("unknown", 0, 8)];
        Assert.Equal(["known", "unknown", "undated"], new DiskOrder(DiskSort.Date, false).Of(programs).Select(item => item.Name));
        Assert.Equal(["known", "undated", "unknown"], new DiskOrder(DiskSort.Size, false).Of(programs).Select(item => item.Name));
    }

    [Theory]
    [InlineData("elan", "élan")]
    [InlineData("FICHIER", "Fichier 10, Fichier 2")]
    [InlineData("10 fich", "Fichier 10")]
    [InlineData("nothing", "")]
    public void ANameIsFoundWithoutAccentsOrCapitals(string typed, string expected)
    {
        var tree = Small();
        var found = Search(tree, typed, DiskOrder.BiggestFirst);
        Assert.Equal(expected, string.Join(", ", found.Items.Select(item => item.Name)));
        Assert.Equal(found.Items.Count, found.Total);
    }

    [Fact]
    public void FoldersAreFoundToo()
    {
        Assert.Contains(Search(SampleDisk.Tree, "steam", DiskOrder.BiggestFirst).Items, item => item.Name == "Steam" && item.Location == @"C:\Program Files (x86)");
        Assert.DoesNotContain(new FileSearch(null, false, "steam").In(SampleDisk.Tree, SamplePc.Now), item => item.Name == "Steam");
    }

    [Fact]
    public void AMillionFilesAreSearchedAndSortedQuickly()
    {
        var tree = SampleMillion.Tree;
        var expected = Enumerable.Range(1, tree.Count - 1).Count(node => tree.Name(node).Contains("ete", StringComparison.OrdinalIgnoreCase)
            || tree.Name(node).Contains("été", StringComparison.OrdinalIgnoreCase));
        foreach (var (typed, sort) in new[] { ("zzz", DiskSort.Size), ("photo 99", DiskSort.Name), ("ete", DiskSort.Name), ("dat", DiskSort.Date), ("dat", DiskSort.Name) })
        {
            var clock = Stopwatch.StartNew();
            var found = Search(tree, typed, DiskOrder.BiggestFirst.Press(sort));
            output.WriteLine($"« {typed} », {sort}: {found.Total:N0} found among {tree.Count:N0} in {clock.ElapsedMilliseconds} ms");
            Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(typed != "ete" || found.Total == expected);
            Assert.True(found.Items.Count <= FileSearch.MostFiles);
        }

        var huge = SampleDisk.Find(tree, "Users", "Huge");
        foreach (var sort in Enum.GetValues<DiskSort>())
        {
            var folders = new SortedFolders(tree, DiskOrder.BiggestFirst.Press(sort));
            var clock = Stopwatch.StartNew();
            folders.Sort([huge]);
            output.WriteLine($"{sort}: {tree.Children(huge).Length:N0} lines sorted in {clock.ElapsedMilliseconds} ms");
            Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void AnAbandonedSearchStops()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => new FileSearch(null, false, "dat").In(SampleDisk.Tree, SamplePc.Now, DiskOrder.BiggestFirst, stop.Token));
    }

    private static FoundItems Search(DiskTree tree, string typed, DiskOrder order) =>
        new FileSearch(null, false, FileSearch.ReadName(typed)) { IncludesFolders = true }.In(tree, SamplePc.Now, order, CancellationToken.None);

    private static FoundItem Item(string name, long size, int day) =>
        new(name, @"C:\", size, new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc), FileCategory.Other);

    private static DiskTree Small()
    {
        var disk = new DiskTreeBuilder(@"C:\");
        disk.AddFile(DiskTree.Root, "zoo", 1, SamplePc.Now, FileCategory.Other);
        disk.AddFile(DiskTree.Root, "Fichier 2", 2, SamplePc.Now.AddDays(-2), FileCategory.Other);
        disk.AddFile(DiskTree.Root, "élan", 3, SamplePc.Now.AddDays(-1), FileCategory.Other);
        disk.AddFile(DiskTree.Root, "Fichier 10", 4, SamplePc.Now.AddDays(-3), FileCategory.Other);
        return disk.Build();
    }
}
