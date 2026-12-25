using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using FlaUI.Core.Definitions;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Tests;

public sealed class DiskTests(ITestOutputHelper output) : IDisposable
{
    private const int Megabyte = 1 << 20;

    private readonly string _memory = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}");
    private readonly ManualClock _clock = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private WindowsDisk Disk => field ??= new WindowsDisk(_memory, _clock);

    public void Dispose()
    {
        if (Directory.Exists(_memory))
        {
            Directory.Delete(_memory, recursive: true);
        }
    }

    [Fact]
    public async Task EverySizeIsTheRealPlaceTaken()
    {
        using var drive = new TestDrive();
        var plain = drive.Write(@"Photos\été 日本.jpg", 3 * Megabyte, 1);
        drive.LinkTo(plain, @"Photos\zz same file.jpg");
        drive.Write(@"Photos\one byte more.jpg", (3 * Megabyte) + 1, 2);
        var compressed = drive.Write(@"Work\zeros.bin", new byte[8 * Megabyte]);
        TestDrive.Run("compact.exe", "/c", compressed);
        var sparse = drive.Reserve(@"Work\sparse.bin", 0, DateTime.UtcNow);
        TestDrive.Run("fsutil.exe", "sparse", "setflag", sparse);
        TestDrive.Run("fsutil.exe", "file", "seteof", sparse, $"{500 * Megabyte}");
        TestDrive.Run("cmd.exe", "/c", "mklink", "/J", drive.Root + "Junction", drive.Root + "Photos");
        var deep = Path.Combine([.. Enumerable.Repeat(new string('d', 60), 8), "deep.bin"]);
        drive.Write(deep, Megabyte, 3);
        drive.Write(@"Closed\secret.bin", Megabyte, 4);
        Close(drive.Root + "Closed");

        var tree = await Scan(drive);

        Assert.Equal(3 * Megabyte, SizeOf(tree, drive, @"Photos\été 日本.jpg"));
        Assert.Equal(0, SizeOf(tree, drive, @"Photos\zz same file.jpg"));
        Assert.True(tree.Is(tree.Find(drive.Root + @"Photos\zz same file.jpg")!.Value, NodeKinds.Link));
        Assert.Equal((3 * Megabyte) + 4096, SizeOf(tree, drive, @"Photos\one byte more.jpg"));
        Assert.Equal((6 * Megabyte) + 4096, SizeOf(tree, drive, "Photos"));
        Assert.InRange(SizeOf(tree, drive, @"Work\zeros.bin"), 0, Megabyte);
        Assert.InRange(SizeOf(tree, drive, @"Work\sparse.bin"), 0, Megabyte);
        Assert.Equal(0, SizeOf(tree, drive, "Junction"));
        Assert.Empty(tree.Children(tree.Find(drive.Root + "Junction")!.Value).ToArray());
        Assert.Equal(Megabyte, SizeOf(tree, drive, deep));
        Assert.Equal(0, SizeOf(tree, drive, "Closed"));
        Assert.Equal(FileCategory.Images, tree.Category(tree.Find(drive.Root + "Photos")!.Value));
        output.WriteLine($"{drive.Drive.Used:N0} bytes used for Windows, {tree.Size(DiskTree.Root):N0} seen");
    }

    [Fact]
    public async Task OnlyRealCopiesAreDuplicates()
    {
        using var drive = new TestDrive();
        var first = drive.Write(@"Films\film.mp4", 5 * Megabyte, 1);
        File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddDays(-9));
        drive.Write(@"Downloads\film (1).mp4", 5 * Megabyte, 1);
        drive.LinkTo(first, @"Films\other name.mp4");
        var almost = File.ReadAllBytes(first);
        almost[^1]++;
        drive.Write(@"Films\almost.mp4", almost);
        File.SetAttributes(drive.Write(@"Cloud\film.mp4", 5 * Megabyte, 1), FileAttributes.Offline);
        drive.Write(@"Windows\film.mp4", 5 * Megabyte, 1);
        drive.Write(@"Small\a.txt", 1000, 1);
        drive.Write(@"Small\b.txt", 1000, 1);

        var tree = await Scan(drive);
        var found = await Disk.FindAsync(tree, DiskFilter.Duplicates, new Progress<double>(), Cancellation);

        Assert.Equal(["film.mp4", "film (1).mp4"], found.Items.Select(item => item.Name));
        Assert.Equal([1, 2], found.Items.Select(item => item.Copy!.Number));
        Assert.All(found.Items, item => Assert.Equal(2, item.Copy!.Count));
    }

    [Fact]
    public async Task LargeOldAndGrownFilesAreFound()
    {
        using var drive = new TestDrive();
        drive.Reserve(@"Videos\old.mkv", 1200L * Megabyte, DateTime.UtcNow.AddYears(-2));
        drive.Reserve(@"Videos\recent.mkv", 1300L * Megabyte, DateTime.UtcNow);
        drive.Write(@"Work\small.bin", Megabyte, 1);

        var tree = await Scan(drive);
        Assert.Equal(["recent.mkv", "old.mkv", "small.bin"], (await Find(tree, DiskFilter.Largest)).Items.Select(item => item.Name).Take(3));
        Assert.Equal(["old.mkv"], (await Find(tree, DiskFilter.LargeAndOld)).Items.Select(item => item.Name));
        Assert.Null((await Find(tree, DiskFilter.Grown)).ComparedWith);

        var firstScan = _clock.Now;
        drive.Write(@"Work\small.bin", 30 * Megabyte, 1);
        _clock.Now += TimeSpan.FromDays(3);
        var grown = await Find(await Scan(drive), DiskFilter.Grown);
        Assert.Equal(firstScan.UtcDateTime, grown.ComparedWith);
        var item = Assert.Single(grown.Items);
        Assert.Equal((drive.Root + "Work", "small.bin", 29L * Megabyte), (item.Location, item.Name, item.Growth));
    }

    [Fact]
    public async Task TheSystemDriveIsReadWithoutAnyRight()
    {
        var drive = Disk.Drives.Single(drive => drive.Root == @"C:\");
        var progress = new List<ScanProgress>();
        var watch = Stopwatch.StartNew();
        var tree = await Disk.ScanAsync(drive, readsProtected: false, new Direct(progress.Add), Cancellation);
        output.WriteLine($"{tree.Count:N0} elements in {watch.Elapsed.TotalSeconds:0.0} s");
        output.WriteLine($"{drive.Used / 1e9:0.0} GB used for Windows, {tree.Size(DiskTree.Root) / 1e9:0.0} GB seen");
        foreach (var node in tree.Children(DiskTree.Root).ToArray().Take(12))
        {
            output.WriteLine($"  {tree.Size(node) / 1e9,6:0.00} GB {tree.Name(node)} ({tree.Category(node)})");
        }

        Assert.NotEmpty(progress);
        Assert.InRange((double)tree.Size(DiskTree.Root) / drive.Used, 0.8, 1.02);
    }

    [Fact]
    public async Task AnAnalysisStopsAtOnce()
    {
        using var stop = new CancellationTokenSource();
        var scan = Disk.ScanAsync(Disk.Drives.Single(drive => drive.Root == @"C:\"), false, new Direct(_ => stop.Cancel()), stop.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scan.WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
    }

    [Fact]
    public void TheRealWindowShowsTheRealDrive()
    {
        using var drive = new TestDrive();
        drive.Reserve(@"Videos\Holidays.mkv", 1300L * Megabyte, DateTime.UtcNow.AddYears(-2));
        drive.Reserve(@"Archives\Backup.zip", 700L * Megabyte, DateTime.UtcNow);
        drive.Write(@"Pictures\sea.jpg", 40 * Megabyte, 1);
        drive.Write(@"Downloads\sea (1).jpg", 40 * Megabyte, 1);
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.Click("Disk", ControlType.ListItem);
        app.Click("Choose a disk", ControlType.ComboBox);
        RunningApp.WaitFor("the drive", () => app.Window.FindAllDescendants(condition => condition.ByControlType(ControlType.ListItem))
            .FirstOrDefault(item => item.Name.StartsWith($"SHINTTEST ({drive.Root[..2]})", StringComparison.Ordinal))).Click();
        app.Click("Analyze", ControlType.Button);
        app.Find("Archives, 700 MB");
        RunningApp.Capture("11 disque carte");
        app.Click("Duplicates");
        app.Find("sea.jpg, 40 MB");
        RunningApp.Capture("12 disque doublons");
        app.Click("Big and old");
        app.Find("Holidays.mkv, 1.3 GB");
        RunningApp.Capture("13 disque gros et anciens");
        app.Quit();
    }

    private static void Close(string folder)
    {
        var info = new DirectoryInfo(folder);
        var access = info.GetAccessControl();
        access.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.ListDirectory, AccessControlType.Deny));
        info.SetAccessControl(access);
    }

    private static long SizeOf(DiskTree tree, TestDrive drive, string name) => tree.Size(tree.Find(drive.Root + name)!.Value);

    private Task<DiskTree> Scan(TestDrive drive) =>
        Disk.ScanAsync(drive.Drive, readsProtected: false, new Progress<ScanProgress>(), Cancellation);

    private Task<FoundItems> Find(DiskTree tree, DiskFilter filter) =>
        Disk.FindAsync(tree, filter, new Progress<double>(), Cancellation);

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Direct(Action<ScanProgress> see) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => see(value);
    }
}
