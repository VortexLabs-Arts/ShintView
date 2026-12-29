using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class DiskTests(ITestOutputHelper output) : IDisposable
{
    private const int Megabyte = 1 << 20;

    private readonly string _memory = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}");
    private readonly ManualClock _clock = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private WindowsDisk Disk => field ??= new WindowsDisk(_memory, new ProtectedScan(Places.Scanner, FingerprintOf(Places.Scanner)), _clock);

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
        var plain = drive.Write(@"Photos\a été 日本.jpg", 3 * Megabyte, 1);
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

        Assert.Equal(3 * Megabyte, SizeOf(tree, drive, @"Photos\a été 日本.jpg"));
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
    public async Task AnAnalysisStopsAtOnce()
    {
        var drive = WindowsDisk.Drives.Single(drive => drive.Root == @"C:\");
        for (var files = 0; files <= 20_000; files += 2_000)
        {
            using var stop = new CancellationTokenSource();
            var stopped = new Stopwatch();
            var scan = Disk.ScanAsync(
                drive,
                false,
                new Direct(progress =>
                {
                    if (progress.Files >= files)
                    {
                        stopped.Start();
                        stop.Cancel();
                    }
                }),
                stop.Token);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scan.WaitAsync(TimeSpan.FromMinutes(1), Cancellation));
            output.WriteLine($"Stopped after {files} files in {stopped.ElapsedMilliseconds} ms");
            Assert.InRange(stopped.ElapsedMilliseconds, 0, 5000);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AnAnalysisStoppedAtTheVeryEndIsNotRemembered(int look)
    {
        using var drive = new TestDrive();
        drive.Write(@"Work\small.bin", Megabyte, 1);
        using var stop = new CancellationTokenSource();
        _clock.WhenRead = () =>
        {
            if (--look == 0)
            {
                stop.Cancel();
            }
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Disk.ScanAsync(drive.Drive, readsProtected: false, new Progress<ScanProgress>(), stop.Token));
        Assert.Empty(Directory.GetFiles(_memory));
    }

    [Fact]
    public void AStoppedScannerIsReallyGone()
    {
        var drive = WindowsDisk.Drives.Single(drive => drive.Root == @"C:\");
        var scan = new ProtectedScan(Places.Scanner, FingerprintOf(Places.Scanner));
        for (var time = 0; time < 3; time++)
        {
            using var stop = new CancellationTokenSource();
            Assert.ThrowsAny<OperationCanceledException>(() => scan.Run(drive, new Direct(_ => stop.Cancel()), stop.Token));
            Assert.Empty(Process.GetProcessesByName("ShintView.Scanner"));
        }
    }

    [Fact]
    public void TheRealWindowShowsTheRealDrive()
    {
        using var drive = new TestDrive();
        drive.Reserve(@"Videos\Holidays.mkv", 1300L * Megabyte, DateTime.UtcNow.AddYears(-2));
        drive.Reserve(@"Archives\Backup.zip", 700L * Megabyte, DateTime.UtcNow);
        drive.Write(@"Pictures\sea.jpg", 40 * Megabyte, 1);
        drive.Write(@"Downloads\sea (1).jpg", 40 * Megabyte, 1);
        drive.Reserve(@"Closed\hidden.bin", 1200L * Megabyte, DateTime.UtcNow);
        Close(drive.Root + "Closed");
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.AnalyzeDrive(drive.Root);
        app.Find("Archives, 700\u00A0MB");
        RunningApp.Capture("11 disque carte");
        app.Click("Read everything");
        app.Click("Continue", ControlType.Button);
        app.Find("Closed, 1.2\u00A0GB");
        RunningApp.Capture("14 disque tout lire");
        app.Click("Duplicates");
        app.Find("sea.jpg, 40\u00A0MB");
        RunningApp.Capture("12 disque doublons");
        app.Click("Big and old");
        app.Find("Holidays.mkv, 1.3\u00A0GB");
        RunningApp.Capture("13 disque gros et anciens");
        app.Quit();
    }

    [Fact]
    public void TheRealWindowOffersTheFastAnalysisFirst()
    {
        using var drive = new TestDrive();
        drive.Reserve(@"Archives\Backup.zip", 700L * Megabyte, DateTime.UtcNow);
        drive.Reserve(@"Closed\hidden.bin", 1200L * Megabyte, DateTime.UtcNow);
        Close(drive.Root + "Closed");
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.ChooseDrive(drive.Root);
        app.Find("Fast analysis", ControlType.Button);
        RunningApp.Capture("19 disque analyse rapide");
        app.Click("Fast analysis", ControlType.Button);
        app.Find("Analyze again", ControlType.Button);
        app.Find("Closed, 1.2\u00A0GB");
        app.Quit();
    }

    [Fact]
    public void TheRealWindowFollowsTheBinEmptiedByWindows()
    {
        using var drive = new TestDrive();
        var file = drive.Write(@"Work\big.bin", 300 * Megabyte, 1);
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.AnalyzeDrive(drive.Root);
        PowerShell.Run($"Add-Type -AssemblyName Microsoft.VisualBasic; [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile('{file}', 'OnlyErrorDialogs', 'SendToRecycleBin')");
        Assert.False(File.Exists(file));
        var total = Format(drive.Drive.Total);
        var full = Wait("the full bin", $"Recycle Bin: {Format(BinSize())}");
        var usedBefore = Wait("the place used", $"{Format(drive.Drive.Used)} of {total}");
        RunningApp.Capture("15 corbeille pleine");

        PowerShell.Run($"Clear-RecycleBin -DriveLetter {drive.Root[0]} -Force");
        var now = BinSize();
        var empty = Wait("the emptied bin", now == 0 ? "Recycle Bin empty" : $"Recycle Bin: {Format(now)}");
        var usedAfter = Wait("the place freed", $"{Format(drive.Drive.Used)} of {total}");
        RunningApp.Capture("16 corbeille videe par Windows");
        output.WriteLine($"{full}, {usedBefore}, then {empty}, {usedAfter}");
        Assert.NotEqual(full, empty);
        Assert.NotEqual(usedBefore, usedAfter);
        app.Quit();

        static long BinSize() => new WindowsBin().MeasureAsync().Result!.Value;

        static string Format(long size) => new Core.Languages.Formatter(new Core.Languages.Localizer()).Size(size);

        string Wait(string what, string text) => RunningApp.WaitFor(what, () => app.Shows(text) ? text : null, seconds: 15);
    }

    [Fact]
    public void TheRealWindowSortsAndSearchesWithoutReadingAgain()
    {
        using var drive = new TestDrive();
        drive.Reserve("Alpha.bin", 100 * Megabyte, new DateTime(2024, 1, 5, 0, 0, 0, DateTimeKind.Utc));
        drive.Reserve("bravo.bin", 300 * Megabyte, new DateTime(2022, 1, 5, 0, 0, 0, DateTimeKind.Utc));
        drive.Reserve("Été.bin", 200 * Megabyte, new DateTime(2023, 1, 5, 0, 0, 0, DateTimeKind.Utc));
        drive.Reserve(@"Holiday\summer été.bin", 50 * Megabyte, new DateTime(2021, 1, 5, 0, 0, 0, DateTimeKind.Utc));
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.AnalyzeDrive(drive.Root);
        Expect("Folders and files", "bravo", "Été", "Alpha");
        app.Click("Name", ControlType.Button);
        Expect("Folders and files", "Alpha", "bravo", "Été");
        app.Click("Name", ControlType.Button);
        Expect("Folders and files", "Été", "bravo", "Alpha");
        app.Click("Modified", ControlType.Button);
        Expect("Folders and files", "Alpha", "Été", "bravo");
        RunningApp.Capture("17 tri par date");
        app.Click("Size", ControlType.Button);
        app.Click("Size", ControlType.Button);
        Expect("Folders and files", "Alpha", "Été", "bravo");

        drive.Write("ete too late.bin", 1000, 1);
        app.Find("Search by name", ControlType.Edit).AsTextBox().Text = "ete";
        const string Note = "Items found: 2. Double-click one to see it on the map.";
        app.Find(Note, ControlType.Text);
        Expect(Note, "summer été", "Été");
        RunningApp.Capture("18 recherche");
        app.Quit();

        void Expect(string list, params string[] names) => RunningApp.WaitFor($"{string.Join(", ", names)} in this order", () =>
        {
            var rows = app.Find(list, ControlType.List).FindAllChildren(condition => condition.ByControlType(ControlType.ListItem))
                .OrderBy(row => row.BoundingRectangle.Top)
                .Select(row => names.FirstOrDefault(name => row.Name.StartsWith($"{name}.bin", StringComparison.Ordinal)))
                .OfType<string>();
            return rows.SequenceEqual(names) ? "found" : null;
        });
    }

    [Fact]
    public async Task ReadingEverythingGivesTheSameSizesAndSeesClosedFolders()
    {
        using var drive = new TestDrive();
        var plain = drive.Write(@"Photos\a été 日本.jpg", 3 * Megabyte, 1);
        drive.LinkTo(plain, @"Photos\zz same file.jpg");
        TestDrive.Run("compact.exe", "/c", drive.Write(@"Work\zeros.bin", new byte[8 * Megabyte]));
        var sparse = drive.Reserve(@"Work\sparse.bin", 0, DateTime.UtcNow);
        TestDrive.Run("fsutil.exe", "sparse", "setflag", sparse);
        TestDrive.Run("fsutil.exe", "file", "seteof", sparse, $"{500 * Megabyte}");
        TestDrive.Run("cmd.exe", "/c", "mklink", "/J", drive.Root + "Junction", drive.Root + "Photos");
        for (var index = 0; index < 5000; index++)
        {
            drive.Write($@"Many\{index % 50}\{index}.txt", 100 + (index * 7), index);
        }

        for (var index = 0; index < 5000; index += 3)
        {
            File.Delete($@"{drive.Root}Many\{index % 50}\{index}.txt");
        }

        drive.Write(@"Closed\secret.bin", Megabyte, 4);
        Close(drive.Root + "Closed");

        var normal = await Scan(drive);
        var whole = await ScanWhole(drive.Drive);

        var differences = 0;
        for (var node = 1; node < normal.Count; node++)
        {
            var path = normal.FullPath(node);
            var other = whole.Find(path);
            Assert.True(other is not null, $"{path} is missing");
            if (!normal.IsFolder(node) && normal.Size(node) != whole.Size(other.Value))
            {
                differences++;
                output.WriteLine($"{path}: {normal.Size(node):N0} then {whole.Size(other.Value):N0}");
            }
        }

        Assert.Equal(0, differences);
        Assert.Equal(0, SizeOf(normal, drive, "Closed"));
        Assert.Equal(Megabyte, SizeOf(whole, drive, @"Closed\secret.bin"));
        output.WriteLine($"{drive.Drive.Used:N0} bytes used for Windows, {whole.Size(DiskTree.Root):N0} seen");
        Assert.InRange((double)whole.Size(DiskTree.Root) / drive.Drive.Used, 0.95, 1.01);
    }

    [Fact]
    public async Task AChangedScannerIsNeverStarted()
    {
        var copy = Path.Combine(Directory.CreateDirectory(_memory).FullName, "ShintView.Scanner.exe");
        await File.WriteAllBytesAsync(copy, [.. await File.ReadAllBytesAsync(Places.Scanner, Cancellation), 0], Cancellation);
        var drive = WindowsDisk.Drives.Single(drive => drive.Root == @"C:\");
        foreach (var fingerprint in new[] { FingerprintOf(Places.Scanner), null })
        {
            var scan = new ProtectedScan(copy, fingerprint);
            Assert.Throws<IOException>(() => scan.Run(drive, new Direct(_ => { }), Cancellation));
        }

        Assert.Empty(Process.GetProcessesByName("ShintView.Scanner"));
    }

    [Theory]
    [InlineData]
    [InlineData("C:")]
    [InlineData("C:", @"..\other")]
    [InlineData(@"C:\Windows", "ShintView.00000000000000000000000000000000")]
    [InlineData("PhysicalDrive0", "ShintView.00000000000000000000000000000000")]
    public void TheScannerRefusesAnythingElse(params string[] arguments)
    {
        using var scanner = Process.Start(new ProcessStartInfo(Places.Scanner, arguments) { UseShellExecute = false })!;
        Assert.True(scanner.WaitForExit(10_000));
        Assert.Equal(2, scanner.ExitCode);
    }

    private static string FingerprintOf(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));

    private Task<DiskTree> ScanWhole(DiskDrive drive) =>
        Disk.ScanAsync(drive, readsProtected: true, new Progress<ScanProgress>(), Cancellation);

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

        public Action? WhenRead { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            WhenRead?.Invoke();
            return Now;
        }
    }

    [Fact]
    public void StoppingWorksInsideAVeryLargeFolder()
    {
        using var drive = new TestDrive();
        for (var index = 0; index < 5000; index++)
        {
            File.Create($"{drive.Root}{index} with a rather long name to fill the memory.txt").Dispose();
        }

        using var stop = new CancellationTokenSource();
        var reports = 0;
        Assert.ThrowsAny<OperationCanceledException>(() => FolderScan.Run(drive.Drive, new Direct(_ => StopAndWait()), stop.Token));
        Assert.Equal(1, reports);

        void StopAndWait()
        {
            reports++;
            stop.Cancel();
            Thread.Sleep(200);
        }
    }

    private sealed class Direct(Action<ScanProgress> see) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => see(value);
    }
}
