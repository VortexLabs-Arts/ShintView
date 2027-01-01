using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using FlaUI.Core.Definitions;
using Microsoft.Win32;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class RecycleTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}")).FullName;

    private readonly WindowsDisk _disk = new("", new ProtectedScan("", null));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task AFileAndAFolderReallyArriveInTheBin()
    {
        using var drive = new TestDrive();
        var file = drive.Write(@"Work\report é.txt", Encoding.UTF8.GetBytes("made by the test"));
        var folder = Path.GetDirectoryName(drive.Write(@"Old\Deep\one.bin", 5000, 1))!;
        folder = Path.GetDirectoryName(folder)!;
        drive.Write(@"Old\two.bin", 7000, 2);

        Assert.Equal(RecycleResult.Done, await Recycle(file));
        Assert.Equal(RecycleResult.Done, await Recycle(folder));

        Assert.False(File.Exists(file));
        Assert.False(Directory.Exists(folder));
        Assert.True(Directory.Exists(drive.Root + "Work"));
        Assert.Equal("made by the test", await File.ReadAllTextAsync(InBin(file), TestContext.Current.CancellationToken));
        Assert.Equal(5000, new FileInfo(Path.Combine(InBin(folder), "Deep", "one.bin")).Length);
        Assert.Equal(7000, new FileInfo(Path.Combine(InBin(folder), "two.bin")).Length);
        Assert.Equal(RecycleResult.NotThere, await Recycle(file));
    }

    [Fact]
    public async Task WhatDoesNotFitInTheBinIsLeftAlone()
    {
        using var drive = new TestDrive();
        var file = drive.Reserve(@"Videos\huge.mkv", 7L << 30, DateTime.UtcNow);
        var answer = await Recycle(file);
        Assert.Equal(7L << 30, new FileInfo(file).Length);
        Assert.Equal(RecycleResult.TooBigForTheBin, answer);
    }

    [Fact]
    public async Task ATooLongPathIsNotCalledTooBig()
    {
        using var drive = new TestDrive();
        var folder = drive.Root + "Work";
        var deep = Path.Combine(folder, new string('a', 120), new string('b', 120));
        Directory.CreateDirectory($@"\\?\{deep}");
        await File.WriteAllTextAsync($@"\\?\{deep}\small.txt", "small", TestContext.Current.CancellationToken);
        Assert.Equal(RecycleResult.TooLongForTheBin, await Recycle(folder));
        Assert.True(File.Exists($@"\\?\{deep}\small.txt"));
        var alone = $@"{deep}\with a longer name.txt";
        await File.WriteAllTextAsync($@"\\?\{alone}", "small", TestContext.Current.CancellationToken);
        Assert.Equal(RecycleResult.TooLongForTheBin, await Recycle(alone));
        Assert.True(File.Exists($@"\\?\{alone}"));
    }

    [Fact]
    public async Task WhatReplacedTheCheckedItemIsLeftAlone()
    {
        using var drive = new TestDrive();
        var file = drive.Write(@"Work\report.txt", 100, 1);
        Assert.Equal(RecycleResult.Done, RecycleGuard.Check(file, out var checkedFile));
        File.Delete(file);
        drive.Write(@"Work\report.txt", 100, 2);
        Assert.Equal(RecycleResult.Changed, await RecycleBin.MoveAsync(checkedFile));
        Assert.True(File.Exists(file));

        var folder = drive.Root + "Work";
        Assert.Equal(RecycleResult.Done, RecycleGuard.Check(folder, out var checkedFolder));
        Directory.Move(folder, drive.Root + "Elsewhere");
        drive.Write(@"Work\other.txt", 100, 3);
        Assert.Equal(RecycleResult.Changed, await RecycleBin.MoveAsync(checkedFolder));
        Assert.True(File.Exists(folder + @"\other.txt"));
        Assert.Equal(RecycleResult.Done, await Recycle(folder));
    }

    [Fact]
    public async Task EvenWithoutTheFirstCheckWindowsErasesNothing()
    {
        using var drive = new TestDrive();
        var file = drive.Reserve(@"Videos\huge.mkv", 7L << 30, DateTime.UtcNow);
        var folder = Path.GetDirectoryName(file)!;
        foreach (var path in new[] { file, folder })
        {
            var move = RecycleBin.MoveAsync(RecycleGuard.Identify(path)!);
            if (await Task.WhenAny(move, Task.Delay(15_000, TestContext.Current.CancellationToken)) != move)
            {
                RunningApp.Capture("question de Windows");
                output.WriteLine(RunningApp.DescribeWindows());
                Assert.Fail("Windows still waits for an answer.");
            }

            Assert.True(File.Exists(file));
            Assert.Equal(RecycleResult.TooBigForTheBin, await move);
        }
    }

    [Fact]
    public async Task WhenTheBinIsTurnedOffNothingIsErased()
    {
        using var drive = new TestDrive();
        Assert.Equal(RecycleResult.Done, await Recycle(drive.Write("first.txt", 100, 1)));
        using (var settings = Registry.CurrentUser.CreateSubKey(
            $@"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\{drive.VolumeId}"))
        {
            output.WriteLine(string.Join(", ", settings.GetValueNames().Select(name => $"{name} = {settings.GetValue(name)}")));
            settings.SetValue("NukeOnDelete", 1);
        }

        var file = drive.Write("second.txt", 100, 2);
        var answer = await Recycle(file);
        Assert.True(File.Exists(file));
        Assert.Equal(RecycleResult.NoBinOnThisDrive, answer);
    }

    [Fact]
    public async Task AFileInUseOrOnlyOnlineOrALinkIsLeftAlone()
    {
        var file = Write("open.txt");
        await using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(RecycleResult.InUse, await Recycle(file));
        }

        Assert.True(File.Exists(file));

        var online = Write(@"Cloud\film.mp4");
        File.SetAttributes(online, FileAttributes.Offline);
        Assert.Equal(RecycleResult.OnlyOnline, await Recycle(online));
        Assert.Equal(RecycleResult.OnlyOnline, await Recycle(Path.GetDirectoryName(online)!));
        Assert.True(File.Exists(online));

        var target = Path.GetDirectoryName(Write(@"Target\kept.txt"))!;
        var junction = Path.Combine(_folder, "Junction");
        TestDrive.Run("cmd.exe", "/c", "mklink", "/J", junction, target);
        Assert.Equal(RecycleResult.Link, await Recycle(junction));
        Assert.True(File.Exists(Path.Combine(target, "kept.txt")));
        Directory.Delete(junction);
    }

    [Fact]
    public void AFolderThatLinksToItselfIsCheckedOnce()
    {
        var folder = Path.GetDirectoryName(Write(@"Loop\a.txt"))!;
        var junction = Path.Combine(folder, "Again");
        TestDrive.Run("cmd.exe", "/c", "mklink", "/J", junction, folder);
        var online = Write(@"Elsewhere\film.mp4");
        File.SetAttributes(online, FileAttributes.Offline);
        var other = Path.Combine(folder, "Other");
        TestDrive.Run("cmd.exe", "/c", "mklink", "/J", other, Path.GetDirectoryName(online)!);
        Assert.Equal(RecycleResult.Done, RecycleGuard.Check(folder, out _));
        Directory.Delete(junction);
        Directory.Delete(other);
    }

    [Fact]
    public async Task ANameThatWindowsWouldMisreadIsLeftAlone()
    {
        var kept = Write(@"Photos\kept.txt");
        var misread = $@"\\?\{Path.Combine(_folder, "Photos ")}";
        Directory.CreateDirectory(misread);
        Assert.Equal(RecycleResult.Refused, await Recycle(Path.Combine(_folder, "Photos ")));
        Assert.True(Directory.Exists(misread));
        Assert.True(File.Exists(kept));
        Directory.Delete(misread);
    }

    [Fact]
    public async Task OnlyWhatWasConfirmedIsMoved()
    {
        var page = Write("page.htm");
        var pictures = Write(@"page_files\picture.png");
        Assert.Equal(RecycleResult.Done, await Recycle(page));
        Assert.False(File.Exists(page));
        Assert.True(File.Exists(pictures));
    }

    [Fact]
    public async Task ACopyIsOnlyMovedWhenAnotherOneIsStillThere()
    {
        var first = Write("a.txt");
        var second = Write("b.txt");
        var different = Write("c.txt", "same size, other");
        Assert.Equal(RecycleResult.LastCopy, await _disk.RecycleAsync(first, [different, first, Path.Combine(_folder, "gone.txt")]));
        Assert.True(File.Exists(first));
        Assert.Equal(RecycleResult.Done, await _disk.RecycleAsync(first, [second]));
        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    [Fact]
    public async Task AFileChangedSinceTheScanStaysWhereItIs()
    {
        var path = Write("report.txt");
        var file = new FileInfo(path);
        FoundItem seen = new(file.Name, file.DirectoryName!, file.Length, file.LastWriteTimeUtc, FileCategory.Documents);
        File.SetLastWriteTimeUtc(path, file.LastWriteTimeUtc.AddMinutes(1));
        Assert.Equal(RecycleResult.Changed, await _disk.RecycleAsync(path, [], seen));
        Assert.True(File.Exists(path));
        File.SetLastWriteTimeUtc(path, seen.Modified!.Value);
        Assert.Equal(RecycleResult.Done, await _disk.RecycleAsync(path, [], seen));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task ProtectedPlacesAreRefusedWhateverTheWayToThem()
    {
        var name = $"shintview-{Guid.NewGuid():N}";
        var windows = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", name);
        var programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), name);
        var junction = Path.Combine(_folder, "ToWindows");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(windows).FullName, "a.txt"), "a", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(programs).FullName, "a.txt"), "a", TestContext.Current.CancellationToken);
            TestDrive.Run("cmd.exe", "/c", "mklink", "/J", junction, windows);
            TestDrive.Run("subst.exe", "Q:", windows);
            string[] ways =
            [
                Path.Combine(windows, "a.txt"),
                windows.ToUpperInvariant(),
                Path.Combine(programs, "a.txt"),
                programs,
                Path.Combine(@"C:\PROGRA~1", name),
                Path.Combine(@"C:\Users\Public\..\..\Windows\Temp", name),
                Path.Combine(junction, "a.txt"),
                @"Q:\a.txt",
            ];
            foreach (var way in ways)
            {
                output.WriteLine($"{way}: {await Recycle(way)}");
                Assert.NotEqual(RecycleResult.Done, await Recycle(way));
            }

            Assert.All(ways[..4], way => Assert.Equal(RecycleResult.Locked, RecycleGuard.Check(way, out _)));
            Assert.Equal(RecycleResult.Locked, RecycleGuard.Check(Path.Combine(junction, "a.txt"), out _));
            Assert.Equal(RecycleResult.NoBinOnThisDrive, await Recycle($@"\\localhost\C$\{Write("shared.txt")[3..]}"));
            Assert.True(File.Exists(Path.Combine(windows, "a.txt")));
            Assert.True(File.Exists(Path.Combine(programs, "a.txt")));
        }
        finally
        {
            TestDrive.Run("subst.exe", "Q:", "/D");
            Directory.Delete(junction);
            Directory.Delete(windows, recursive: true);
            Directory.Delete(programs, recursive: true);
        }
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\ProgramData")]
    [InlineData(@"C:\Program Files (x86)")]
    [InlineData("%USERPROFILE%")]
    [InlineData("%APPDATA%")]
    [InlineData("%LOCALAPPDATA%")]
    [InlineData(@"%LOCALAPPDATA%\Microsoft")]
    [InlineData(@"%USERPROFILE%\Documents")]
    [InlineData(@"%USERPROFILE%\Desktop")]
    [InlineData(@"%USERPROFILE%\NTUSER.DAT")]
    public void PlacesThatWindowsNeedsAreLocked(string path) =>
        Assert.Equal(RecycleResult.Locked, RecycleGuard.Check(Environment.ExpandEnvironmentVariables(path), out _));

    [Fact]
    public void TheRealWindowAsksThenMovesToTheBin()
    {
        const string Row = "Holidays.mkv, 600\u00A0MB";
        using var drive = new TestDrive();
        var file = drive.Reserve(@"Videos\Holidays.mkv", 600L << 20, DateTime.UtcNow);
        drive.Reserve(@"Videos\Kept.mkv", 100L << 20, DateTime.UtcNow);
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "en" });
        app.AnalyzeDrive(drive.Root);
        app.Click("20 biggest");
        app.Find(Row).FindFirstDescendant(condition => condition.ByControlType(ControlType.Button))!.Click();
        app.Find("Move this to the Recycle Bin?");
        RunningApp.Capture("15 corbeille confirmation");
        Assert.True(File.Exists(file));
        app.Click("Cancel", ControlType.Button);
        Assert.True(File.Exists(file));
        app.Find(Row).FindFirstDescendant(condition => condition.ByControlType(ControlType.Button))!.Click();
        app.FindLast("Move to Recycle Bin", ControlType.Button).Click();
        RunningApp.WaitFor("the end of the move", () => File.Exists(file) ? null : "moved");
        app.WaitUntilGone(Row);
        RunningApp.Capture("16 corbeille apres");
        Assert.Equal(600L << 20, new FileInfo(InBin(file)).Length);
        app.Quit();
    }

    // Beside each item, the bin keeps a small file with its first place.
    private static string InBin(string path)
    {
        var bin = Path.Combine(Path.GetPathRoot(path)!, "$Recycle.Bin", WindowsIdentity.GetCurrent().User!.Value);
        var note = Directory.EnumerateFiles(bin, "$I*").Single(file =>
            Encoding.Unicode.GetString(File.ReadAllBytes(file)[28..]).TrimEnd('\0').Equals(path, StringComparison.OrdinalIgnoreCase));
        return Path.Combine(bin, "$R" + Path.GetFileName(note)[2..]);
    }

    private Task<RecycleResult> Recycle(string path) => _disk.RecycleAsync(path, []);

    private string Write(string name, string text = "made by the test")
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
