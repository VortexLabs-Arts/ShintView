using System.Diagnostics;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Past;

namespace ShintView.Tests.Rules;

public sealed class SlowdownTests(ITestOutputHelper output)
{
    private static readonly DateTime Start = new(2026, 12, 1, 14, 0, 0);

    private readonly SlowdownRecorder _recorder = new();

    [Fact]
    public void ASlowdownKeepsItsThreeGreediestPrograms()
    {
        Play(0, 60, null, []);
        Play(60, 180, AlertLevel.High, [Program("Quiet", 1), Program("Second", 20), Program("First", 60), Program("Third", 10)]);
        Play(240, 60, null, []);
        var slowdown = Assert.Single(_recorder.Past.Slowdowns);
        Assert.Equal(["First", "Second", "Third"], slowdown.Programs);
        Assert.Equal(Start.AddSeconds(60), slowdown.Start);
        Assert.Equal(179, slowdown.Duration.TotalSeconds);
        Assert.False(slowdown.IsOngoing);
        Assert.Equal(Start, _recorder.Past.WatchedSince);
    }

    [Fact]
    public void ASlowdownThatStartsAgainAtOnceIsTheSame()
    {
        Play(0, 60, AlertLevel.High, []);
        Play(60, 30, null, []);
        Play(90, 60, AlertLevel.Critical, []);
        var slowdown = Assert.Single(_recorder.Past.Slowdowns);
        Assert.Equal(AlertLevel.Critical, slowdown.Level);
        Assert.True(slowdown.IsOngoing);
    }

    [Fact]
    public void ALightLoadIsNotASlowdown()
    {
        Play(0, 600, AlertLevel.Watch, []);
        Assert.Empty(_recorder.Past.Slowdowns);
    }

    [Fact]
    public void AnythingOlderThanAnHourIsForgotten()
    {
        Play(0, 60, AlertLevel.High, [Program("Old", 50)]);
        Play(60, 3500, null, []);
        Assert.Single(_recorder.Past.Slowdowns);
        Play(3560, 120, null, []);
        Assert.Empty(_recorder.Past.Slowdowns);
    }

    [Fact]
    public void AfterSleepingTheWatchStartsAgain()
    {
        Play(0, 60, AlertLevel.High, []);
        Play(1800, 60, null, []);
        Assert.Equal(Start.AddSeconds(1800), _recorder.Past.WatchedSince);
        Assert.False(Assert.Single(_recorder.Past.Slowdowns).IsOngoing);
    }

    [Fact]
    public void TheHistoryOutlivesTheHourAndARestart()
    {
        Play(0, 60, AlertLevel.High, [Program("Old", 60)]);
        Play(60, 7200, null, []);
        Assert.Empty(_recorder.Past.Slowdowns);
        var old = Assert.Single(_recorder.History);
        Assert.Equal((0.6, "Old"), (Math.Round(old.TopShare, 2), old.Programs[0]));

        var next = new SlowdownRecorder();
        next.Restore([old with { IsOngoing = true }], Start.AddDays(1));
        Assert.False(Assert.Single(next.History).IsOngoing);
        next = new SlowdownRecorder();
        next.Restore([old], Start.AddDays(120));
        Assert.Empty(next.History);
    }

    [Fact]
    public void TheFileIsOnlyWrittenWhenSomethingHappens()
    {
        Assert.Equal(0, Play(0, 3600, null, []));
        Assert.Equal(1, Play(3600, 60, AlertLevel.High, [Program("Busy", 90)]));
        Assert.Equal(1, Play(3660, 600, null, []));
        Assert.Equal(12, Play(4260, 3600, AlertLevel.High, [Program("Busy", 90)]));
    }

    [Fact]
    public void AnErasedSlowdownStartsAgainFromTheErasing()
    {
        Play(0, 120, AlertLevel.High, [Program("Busy", 90)]);
        _recorder.Erase(Start.AddSeconds(119));
        Assert.Empty(_recorder.History);
        var diagnosis = new Diagnosis(AlertLevel.High, Measure.Processor, "processor.high.many", null, TimeSpan.FromMinutes(2));
        _recorder.Add(Start.AddSeconds(120), new Verdict(diagnosis, [diagnosis]), [], 1);
        Assert.Equal(Start.AddSeconds(119), Assert.Single(_recorder.History).Start);
    }

    [Fact]
    public void AVeryLongHistoryStaysSmall()
    {
        var all = Enumerable.Range(0, 3000).Select(index => new Slowdown(
            Start.AddMinutes(-3000 + index), TimeSpan.FromMinutes(1), Measure.Memory, AlertLevel.High, ["One", "Two", "Three"]));
        _recorder.Restore(all, Start);
        Assert.Equal(500, _recorder.History.Count);
        Assert.Equal(Start.AddMinutes(-1), _recorder.History[^1].Start);
    }

    [Fact]
    public void ADayOfRecordingCostsAlmostNothing()
    {
        const int day = 24 * 3600;
        ProgramUsage[] programs = [.. Enumerable.Range(0, 80).Select(index => Program($"Program {index}", index))];
        var before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        var writes = 0;
        for (var hour = 0; hour < day; hour += 3600)
        {
            writes += Play(hour, 3400, null, programs) + Play(hour + 3400, 200, AlertLevel.High, programs);
        }

        var time = watch.Elapsed;
        var file = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}", "slowdowns.json");
        _recorder.Restore(Enumerable.Repeat(_recorder.History[0], 500), Start.AddDays(1));
        watch.Restart();
        Assert.True(new PastFile<IReadOnlyList<Slowdown>>(file, PastJson.Default.IReadOnlyListSlowdown).Save(_recorder.History));
        output.WriteLine(
            $"One day: {time.TotalMilliseconds:0} ms, {(GC.GetAllocatedBytesForCurrentThread() - before) / 1024} KB, {writes} writes. "
            + $"Longest file: {new FileInfo(file).Length / 1024} KB in {watch.ElapsedMilliseconds} ms");
        Assert.InRange(time, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        Assert.InRange(writes, 24, 60);
        Assert.InRange(new FileInfo(file).Length, 1, 200 << 10);
    }

    private static ProgramUsage Program(string name, double percent) => new(name, name, ProgramLock.None, [new ProcessUsage(name, percent, 1, 0)]);

    private int Play(int from, int seconds, AlertLevel? level, ProgramUsage[] programs)
    {
        var news = 0;
        for (var second = from; second < from + seconds; second++)
        {
            var diagnosis = new Diagnosis(level ?? AlertLevel.Calm, Measure.Processor, "processor.high.many", null);
            news += _recorder.Add(Start.AddSeconds(second), level is null ? Verdict.Fine : new Verdict(diagnosis, [diagnosis]), programs, 1000) ? 1 : 0;
        }

        return news;
    }
}
