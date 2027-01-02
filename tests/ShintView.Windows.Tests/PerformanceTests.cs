using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using FlaUI.Core.Definitions;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class PerformanceTests(ITestOutputHelper output)
{
    private static readonly AppSettings Ready = new() { HasFinishedWelcome = true, Language = "en" };

    [Theory]
    [InlineData("ready-made widget")]
    [InlineData("created widget")]
    public void TheWidgetAloneStaysLightForALongTime(string kind)
    {
        var length = TimeSpan.FromMinutes(double.Parse(
            Environment.GetEnvironmentVariable("SHINTVIEW_MINUTES") ?? "1", CultureInfo.InvariantCulture));
        using var app = new RunningApp(
            settings: kind == "created widget" ? Ready with { Widget = WithEveryLook() } : Ready, arguments: "--background");
        Thread.Sleep(TimeSpan.FromSeconds(20));
        var readings = new List<(double Processor, double Memory)>();
        var watch = Stopwatch.StartNew();
        var before = app.Process.TotalProcessorTime;
        var start = before;
        while (watch.Elapsed < length)
        {
            Thread.Sleep(TimeSpan.FromSeconds(10));
            app.Process.Refresh();
            var now = app.Process.TotalProcessorTime;
            readings.Add((Share(now - before, TimeSpan.FromSeconds(10)), app.Process.PrivateMemorySize64 / 1048576.0));
            before = now;
        }

        var average = Share(app.Process.TotalProcessorTime - start, watch.Elapsed);
        output.WriteLine($"{watch.Elapsed.TotalMinutes:0.0} minutes, {Environment.ProcessorCount} cores");
        output.WriteLine($"Processor: {average:0.00} % on average, {readings.Max(reading => reading.Processor):0.00} % at most over 10 s");
        output.WriteLine($"Memory: {readings.Average(reading => reading.Memory):0} MB on average, {readings.Max(reading => reading.Memory):0} MB at most");
        output.WriteLine($"Working set at the end: {app.Process.WorkingSet64 / 1048576.0:0} MB");
        foreach (var part in readings.Chunk(Math.Max(1, readings.Count / 10)))
        {
            output.WriteLine($"  {part.Average(reading => reading.Processor):0.00} %  {part.Average(reading => reading.Memory):0.0} MB");
        }

        RunningApp.Capture($"{kind} apres la mesure");
        app.ChooseInTray("Open ShintView");
        app.Find("What uses your PC the most");
        Thread.Sleep(TimeSpan.FromSeconds(5));
        output.WriteLine($"Memory with the window open: {MemoryOf(app):0} MB");
        app.Window.Close();
        Thread.Sleep(TimeSpan.FromSeconds(20));
        output.WriteLine($"Memory 20 s after closing it: {MemoryOf(app):0} MB");
        Assert.InRange(average, 0, 1);
        Assert.InRange(readings.Max(reading => reading.Memory), 0, 150);
        var third = readings.Count / 3;
        Assert.InRange(
            readings[^third..].Average(reading => reading.Memory) - readings[third..^third].Average(reading => reading.Memory), -150, 5);
        app.Quit();

        static double MemoryOf(RunningApp app)
        {
            app.Process.Refresh();
            return app.Process.PrivateMemorySize64 / 1048576.0;
        }
    }

    private static WidgetStyle WithEveryLook()
    {
        var design = new WidgetDesign();
        foreach (var look in Enum.GetValues<PieceLook>())
        {
            var value = Enum.GetValues<PieceValue>().First(value => Catalogue.LooksOf(value).Contains(look));
            design = design.Add(Catalogue.Create(value, look)) ?? design;
        }

        return new WidgetStyle { Model = WidgetModel.Created, Design = design };
    }

    [Fact]
    public void TheWindowOpensQuickly()
    {
        var times = new List<long>();
        for (var turn = 0; turn < 6; turn++)
        {
            using var app = new RunningApp(settings: Ready);
            app.Find("What uses your PC the most");
            times.Add(app.Watch.ElapsedMilliseconds);
            app.Quit();
        }

        output.WriteLine($"First opening: {times[0]} ms. Next ones: {string.Join(", ", times[1..])} ms.");
        Assert.InRange(Middle(times[1..]), 0, 2000);
    }

    [Fact]
    public void TheWindowOpensAsQuicklyAsInThePreviousVersion()
    {
        var previous = Environment.GetEnvironmentVariable("SHINTVIEW_PREVIOUS_APP");
        Assert.SkipUnless(File.Exists(previous), "The previous version was not built.");
        var (old, current) = (new List<long>(), new List<long>());
        for (var turn = 0; turn < 10; turn++)
        {
            foreach (var (path, times) in new[] { (previous, old), (Places.App, current) })
            {
                Assert.True(new SettingsFile(Path.Combine(Places.Settings, "settings.json")).Save(Ready));
                using var app = new RunningApp(Process.Start(path));
                app.Find("What uses your PC the most");
                times.Add(app.Watch.ElapsedMilliseconds);
                app.Quit();
            }
        }

        output.WriteLine($"Previous version: {string.Join(", ", old)} ms. This one: {string.Join(", ", current)} ms.");
        var (before, now) = (Middle(old), Middle(current));
        output.WriteLine($"Middle values: {before} ms before, {now} ms now");
        Assert.InRange(now, 0, before * 1.15);
    }

    [Fact]
    public void TheListOfProgramsStaysAsLightAsInThePreviousVersion()
    {
        var previous = Environment.GetEnvironmentVariable("SHINTVIEW_PREVIOUS_APP");
        Assert.SkipUnless(File.Exists(previous), "The previous version was not built.");
        var (old, current) = (new List<double>(), new List<double>());
        for (var turn = 0; turn < 5; turn++)
        {
            foreach (var (path, shares) in new[] { (previous, old), (Places.App, current) })
            {
                Assert.True(new SettingsFile(Path.Combine(Places.Settings, "settings.json")).Save(Ready));
                using var app = new RunningApp(Process.Start(path));
                app.Find("What uses your PC the most");
                app.Click("Programs");
                Thread.Sleep(TimeSpan.FromSeconds(15));
                app.Process.Refresh();
                var before = app.Process.TotalProcessorTime;
                var watch = Stopwatch.StartNew();
                Thread.Sleep(TimeSpan.FromSeconds(30));
                app.Process.Refresh();
                shares.Add(Share(app.Process.TotalProcessorTime - before, watch.Elapsed));
                app.Quit();
            }
        }

        var (was, now) = (old.Order().ElementAt(2), current.Order().ElementAt(2));
        output.WriteLine($"Previous version: {string.Join(", ", old.Select(share => $"{share:0.00}"))} %.");
        output.WriteLine($"This one: {string.Join(", ", current.Select(share => $"{share:0.00}"))} %.");
        output.WriteLine($"Middle values: {was:0.00} % before, {now:0.00} % now");
        Assert.InRange(now, 0, was * 1.5);
    }

    [Fact]
    public async Task AMillionFilesAreRead()
    {
        const int Folders = 1000;
        const int FilesInEach = 1000;
        using var drive = new TestDrive();
        var watch = Stopwatch.StartNew();
        Parallel.For(0, Folders, index =>
        {
            var folder = Directory.CreateDirectory($@"{drive.Root}{index / 100}\{index}").FullName;
            for (var file = 0; file < FilesInEach; file++)
            {
                using var _ = File.Create($@"{folder}\{file}.txt");
            }
        });
        output.WriteLine($"{Folders * FilesInEach:N0} files created in {watch.Elapsed.TotalSeconds:0} s");

        var memory = Directory.CreateTempSubdirectory("shintview-").FullName;
        var disk = new WindowsDisk(
            memory, new ProtectedScan(Places.Scanner, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Places.Scanner)))));
        try
        {
            foreach (var readsProtected in new[] { false, true })
            {
                watch.Restart();
                var tree = await disk.ScanAsync(
                    drive.Drive, readsProtected, new Progress<ScanProgress>(), TestContext.Current.CancellationToken);
                output.WriteLine($"{(readsProtected ? "With" : "Without")} rights: {tree.Count:N0} elements in {watch.Elapsed.TotalSeconds:0.0} s");
                Assert.InRange(tree.Count, Folders * FilesInEach, int.MaxValue);
                Assert.InRange(watch.Elapsed.TotalSeconds, 0, 15);
            }
        }
        finally
        {
            Directory.Delete(memory, recursive: true);
        }
    }

    [Fact]
    public void ClosingTheWindowGivesBackTheMemoryOfTheDisks()
    {
        const int Folders = 500;
        const int FilesInEach = 1000;
        const int Drives = 2;
        using var first = new TestDrive();
        using var second = new TestDrive();
        Parallel.For(0, Drives * Folders, index =>
        {
            var folder = Directory.CreateDirectory($@"{(index % Drives == 0 ? first : second).Root}{index / 100}\{index}").FullName;
            for (var file = 0; file < FilesInEach; file++)
            {
                using var _ = File.Create($@"{folder}\{file}.txt");
            }
        });

        using var app = new RunningApp(settings: Ready);
        app.Find("What uses your PC the most");
        app.Window.Close();
        var before = MemoryLater("closed, before any scan");
        app.ChooseInTray("Open ShintView");
        app.AnalyzeDrive(first.Root);
        app.AnalyzeDrive(second.Root);
        var kept = MemoryLater("open, with both disks");
        app.Click("Home", ControlType.ListItem);
        app.Click("Disk", ControlType.ListItem);
        app.Find("Analyze again", ControlType.Button);
        app.Window.Close();
        var after = MemoryLater("closed again");
        Assert.InRange(kept - before, 50, 1000);
        Assert.InRange(after - before, -1000, 25);
        app.ChooseInTray("Open ShintView");
        app.Click("Disk", ControlType.ListItem);
        app.Find("Analyze", ControlType.Button);
        app.Quit();

        double MemoryLater(string moment)
        {
            Thread.Sleep(TimeSpan.FromSeconds(20));
            app.Process.Refresh();
            var memory = app.Process.PrivateMemorySize64 / 1048576.0;
            output.WriteLine($"{moment}: {memory:0} MB");
            return memory;
        }
    }

    [Fact]
    public void TheAnimationsDoNotSlowTheReadingOfADisk()
    {
        const int Folders = 400;
        const int FilesInEach = 1000;
        const int Turns = 5;
        using var drive = new TestDrive();
        Parallel.For(0, Folders, index =>
        {
            var folder = Directory.CreateDirectory($@"{drive.Root}{index / 100}\{index}").FullName;
            for (var file = 0; file < FilesInEach; file++)
            {
                using var _ = File.Create($@"{folder}\{file}.txt");
            }
        });

        using var animations = new WindowsAnimations();
        var times = new Dictionary<bool, List<long>> { [false] = [], [true] = [] };
        var work = new Dictionary<bool, List<double>> { [false] = [], [true] = [] };
        for (var turn = 0; turn < Turns; turn++)
        {
            foreach (var moves in new[] { false, true })
            {
                WindowsAnimations.Turn(moves);
                using var app = new RunningApp(settings: Ready);
                app.ChooseDrive(drive.Root);
                app.Process.Refresh();
                var before = app.Process.TotalProcessorTime;
                var watch = Stopwatch.StartNew();
                app.Click("Analyze", ControlType.Button);
                app.Find("Analyze again", ControlType.Button);
                times[moves].Add(watch.ElapsedMilliseconds);
                app.Process.Refresh();
                work[moves].Add((app.Process.TotalProcessorTime - before).TotalMilliseconds);
                app.Quit();
            }
        }

        foreach (var moves in new[] { false, true })
        {
            output.WriteLine($"Animations {(moves ? "on" : "off")}: {string.Join(", ", times[moves])} ms, processor time {string.Join(", ", work[moves].Select(one => $"{one:0}"))} ms.");
        }

        var (still, moving) = (Middle(times[false]), Middle(times[true]));
        output.WriteLine($"Middle values: {still} ms without, {moving} ms with");
        Assert.InRange(moving, 0, still * 1.15);
    }

    private static long Middle(List<long> times) => times.Order().ElementAt(times.Count / 2);

    private static double Share(TimeSpan used, TimeSpan elapsed) => 100 * used / elapsed / Environment.ProcessorCount;
}
