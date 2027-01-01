using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class RuleTests
{
    private readonly RuleEngine _engine = new();
    private DateTime _now = SamplePc.Now;

    [Fact]
    public void MemoryNeedsThirtySeconds()
    {
        Assert.Equal(AlertLevel.Calm, After(29, memory: 85).Main.Level);
        Assert.Equal(AlertLevel.High, After(2, memory: 85).Main.Level);
    }

    [Fact]
    public void ADiskAlertIsImmediate() => Assert.Equal(AlertLevel.Critical, After(1, disk: 96).Main.Level);

    [Fact]
    public void TheProcessorIsOrangeAfterFiveMinutesAndRedAfterTen()
    {
        Assert.Equal(AlertLevel.Calm, After(299, processor: 99).Main.Level);
        Assert.Equal(AlertLevel.High, After(2, processor: 99).Main.Level);
        Assert.Equal(AlertLevel.High, After(298, processor: 99).Main.Level);
        var verdict = After(2, processor: 99);
        Assert.Equal(AlertLevel.Critical, verdict.Main.Level);
        Assert.Equal(10, (int)verdict.Main.Duration.TotalMinutes);
    }

    [Fact]
    public void ALevelIsKeptUntilFivePointsBelow()
    {
        Assert.Equal(AlertLevel.Critical, After(31, memory: 91).Main.Level);
        Assert.Equal(AlertLevel.Critical, After(1, memory: 85.5).Main.Level);
        Assert.Equal(AlertLevel.High, After(1, memory: 84.5).Main.Level);
        Assert.Equal(AlertLevel.High, After(1, memory: 75.5).Main.Level);
        Assert.Equal(AlertLevel.Watch, After(1, memory: 74.5).Main.Level);
        Assert.Equal(AlertLevel.Calm, After(1, memory: 64.5).Main.Level);
    }

    [Fact]
    public void AValueThatTremblesDoesNotBlink()
    {
        After(31, memory: 71);
        for (var turn = 0; turn < 20; turn++)
        {
            Assert.Equal(AlertLevel.Watch, After(1, memory: turn % 2 == 0 ? 69 : 71).Main.Level);
        }
    }

    [Fact]
    public void ASingleSpikeIsNotEnough()
    {
        After(1, processor: 91);
        Assert.Equal(AlertLevel.Calm, After(400, processor: 86).Main.Level);
    }

    [Fact]
    public void SleepDoesNotCountAsTimeAbove()
    {
        After(5, memory: 85);
        _now += TimeSpan.FromHours(3);
        Assert.Equal(AlertLevel.Calm, After(5, memory: 85).Main.Level);
    }

    [Fact]
    public void AMissingValueIsNeverAnAlert()
    {
        var snapshot = SamplePc.Critical.Snapshot;
        Assert.Null(snapshot.GraphicsPercent);
        Assert.DoesNotContain(After(1, disk: 96).All, diagnosis => diagnosis.Cause == Measure.Graphics);
    }

    [Fact]
    public void TheWorstCauseComesFirstAndTheOthersAreKept()
    {
        var verdict = After(31, memory: 75, disk: 96);
        Assert.Equal("disk.critical", verdict.Main.Message);
        Assert.Equal(AlertLevel.Watch, verdict.LevelOf(Measure.Memory));
        Assert.Equal(AlertLevel.Calm, verdict.LevelOf(Measure.Processor));
    }

    [Fact]
    public void TheResponsibleProgramIsNamed()
    {
        var browser = Program(@"C:\Program Files\Google\Chrome\Application\chrome.exe", memory: 60);
        var game = Program(@"D:\Jeux\game.exe", memory: 50);
        var small = Program(@"C:\Outils\small.exe", memory: 10);
        var windows = Program(@"C:\Windows\System32\svchost.exe", memory: 70, isLocked: true);
        Assert.Equal("memory.high.browser", Message(browser, small));
        Assert.Equal("memory.high.program", Message(windows, game, small));
        Assert.Equal("memory.high.many", Message(small));

        string Message(params ProgramUsage[] programs)
        {
            var verdict = new RuleTests().After(31, memory: 85, programs: programs);
            Assert.NotEqual(ProgramLock.Windows, verdict.Main.Program!.Lock);
            return verdict.Main.Message;
        }
    }

    [AvaloniaTheory]
    [InlineData(75, 20, "The memory is 75% full.")]
    [InlineData(85, 20, "The memory is 85% full.")]
    [InlineData(95, 20, "The memory is 95% full.")]
    [InlineData(40, 95, "The processor has been working hard for 10 minutes.")]
    public void WithoutAKnownProgramNobodyIsBlamed(double memory, double processor, string expected)
    {
        Texts.Current.Use("en");
        var verdict = After(601, processor: processor, memory: memory, programs: []);
        var text = DiagnosisText.From(verdict.Main, Snapshot(processor, memory, 45));
        Assert.EndsWith(".unknown", verdict.Main.Message, StringComparison.Ordinal);
        Assert.StartsWith(expected, text.Cause.Replace('\u00A0', ' '), StringComparison.Ordinal);
        Assert.DoesNotContain("Windows", text.Title + text.Cause + text.Advice, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsAtWorkIsNotBlamedOnAProgram()
    {
        var update = Program(@"C:\Windows\System32\TiWorker.exe", processor: 90, isLocked: true);
        Assert.Equal("processor.high.windows", After(301, processor: 95, programs: [update]).Main.Message);
    }

    [Fact]
    public void AShortEffortIsExplainedWithoutAlert()
    {
        var export = Program(@"C:\Outils\export.exe", processor: 90);
        var verdict = After(12, processor: 95, programs: [export]);
        Assert.Equal(AlertLevel.Calm, verdict.Main.Level);
        Assert.Equal("fine.busy", verdict.Main.Message);
        Assert.Empty(verdict.All);
    }

    [Fact]
    public void ChangedThresholdsAreUsedAtOnce()
    {
        IReadOnlyList<MeasureThresholds> strict =
        [
            .. MeasureThresholds.Defaults.Select(value => value.Measure == Measure.Disk
                ? value with { Watch = new(30, TimeSpan.Zero) }
                : value),
        ];
        Assert.Equal(AlertLevel.Calm, After(1).Main.Level);
        Assert.Equal(AlertLevel.Watch, _engine.Judge(Snapshot(20, 40, 45), [], strict).Main.Level);
    }

    [Fact]
    public void TheHistoryKeepsOneHourAndNothingMore()
    {
        var history = new MeasureHistory();
        for (var second = 0; second < 5000; second++)
        {
            history.Add(Snapshot(second % 100, 40, 45) with { Time = SamplePc.Now.AddSeconds(second) });
        }

        Assert.Equal(3600, history.Count);
        Assert.Equal(SamplePc.Now.AddSeconds(1400), history[0].Time);
        Assert.Equal(SamplePc.Now.AddSeconds(4999), history[^1].Time);
        Assert.Equal(history.Select(snapshot => snapshot.Time).Order(), history.Select(snapshot => snapshot.Time));
    }

    private static ProgramUsage Program(string path, double processor = 0, double memory = 0, bool isLocked = false) => new(
        path,
        path,
        isLocked ? ProgramLock.Windows : ProgramLock.None,
        [new ProcessUsage(path, processor, (long)(memory * 1000), 0)]);

    private static SystemSnapshot Snapshot(double processor, double memory, double disk) => new(
        SamplePc.Now, processor, (long)(memory * 1000), 100_000, null, "C:", (long)(disk * 1000), 100_000);

    private Verdict After(
        int seconds, double processor = 20, double memory = 40, double disk = 45, IReadOnlyList<ProgramUsage>? programs = null)
    {
        var verdict = Verdict.Fine;
        for (var second = 0; second < seconds; second++)
        {
            _now = _now.AddSeconds(1);
            verdict = _engine.Judge(
                Snapshot(processor, memory, disk) with { Time = _now }, programs ?? [], MeasureThresholds.Defaults);
        }

        return verdict;
    }
}
