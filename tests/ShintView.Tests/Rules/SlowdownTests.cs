using ShintView.Core.Alerts;
using ShintView.Core.Measures;

namespace ShintView.Tests.Rules;

public sealed class SlowdownTests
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

    private static ProgramUsage Program(string name, double percent) => new(name, name, ProgramLock.None, [new ProcessUsage(name, percent, 1, 0)]);

    private void Play(int from, int seconds, AlertLevel? level, ProgramUsage[] programs)
    {
        for (var second = from; second < from + seconds; second++)
        {
            var diagnosis = new Diagnosis(level ?? AlertLevel.Calm, Measure.Processor, "processor.high.many", null);
            _recorder.Add(Start.AddSeconds(second), level is null ? Verdict.Fine : new Verdict(diagnosis, [diagnosis]), programs);
        }
    }
}
