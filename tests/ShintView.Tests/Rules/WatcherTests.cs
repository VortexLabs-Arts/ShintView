using Avalonia.Headless.XUnit;
using ShintView.App.Desktop;
using ShintView.App.Theme;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class WatcherTests : IDisposable
{
    private readonly SampleMeter _meter = new();
    private readonly ShellViewModel _shell = new(
        new Preferences(new AppSettings { HasFinishedWelcome = true }),
        new AppServices(new SamplePrograms(), new SampleDiskActions(), new SampleSounds(), new SampleIcons(), new SampleUpdates(), new SampleHardware(), SampleAnalysis.Services()));

    [AvaloniaFact]
    public void TheHomePageFollowsTheMeasures()
    {
        Texts.Current.Use("en");
        using var watcher = Watch();
        watcher.IsWindowOpen = true;
        Assert.Equal(PageState.Loading, _shell.Home.State);
        Pass(watcher, 2);
        Assert.Equal(PageState.Ready, _shell.Home.State);
        Assert.Equal("84%", _shell.Home.Measures.Single(slot => slot.Content.Measure == Measure.Memory).Content.Value);
        Assert.NotEmpty(_shell.Programs.Slots);
    }

    [AvaloniaFact]
    public void AClosedWindowCostsFewerReadingsAndCatchesUpWhenOpened()
    {
        using var watcher = Watch();
        Pass(watcher, 20);
        Assert.Equal(4, _meter.ProgramReadings);
        Assert.Equal(PageState.Loading, _shell.Home.State);
        watcher.IsWindowOpen = true;
        Assert.Equal(PageState.Ready, _shell.Home.State);
        Pass(watcher, 3);
        Assert.Equal(7, _meter.ProgramReadings);
    }

    [AvaloniaFact]
    public void AnAlertIsRaisedOnceAndNeverWhenQuiet()
    {
        using var watcher = Watch();
        var alerts = new List<Diagnosis>();
        watcher.Alerted += (alert, _) => alerts.Add(alert);
        Pass(watcher, 120);
        Assert.Equal(AlertLevel.High, Assert.Single(alerts).Level);

        using var quiet = Watch();
        quiet.Alerted += (alert, _) => alerts.Add(alert);
        _shell.Preferences.Quiet = Quiet.Always;
        Pass(quiet, 120);
        Assert.Single(alerts);
    }

    [AvaloniaFact]
    public void WindowsRefusingTheMeasuresIsExplained()
    {
        using var watcher = Watch();
        watcher.IsWindowOpen = true;
        _meter.IsBroken = true;
        Pass(watcher, 2);
        Assert.Equal(PageState.Loading, _shell.Home.State);
        Pass(watcher, 1);
        Assert.Equal(PageState.Failed, _shell.Home.State);
        _meter.IsBroken = false;
        Pass(watcher, 1);
        Assert.Equal(PageState.Ready, _shell.Home.State);
    }

    public void Dispose() => _meter.Dispose();

    private PcWatcher Watch() => new(
        _meter, _shell, new WidgetViewModel(_shell.Preferences.Widget, _shell.Preferences.Thresholds));

    private void Pass(PcWatcher watcher, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            _meter.Now = _meter.Now.AddSeconds(1);
            var (snapshot, programs) = watcher.Read(_meter.Now);
            watcher.Show(snapshot, programs);
        }
    }

    private sealed class SampleMeter : IPcMeter
    {
        public DateTime Now { get; set; } = SamplePc.Now;

        public bool IsBroken { get; set; }

        public int ProgramReadings { get; private set; }

        public SystemSnapshot? ReadSystem(DateTime now) =>
            IsBroken ? throw new InvalidOperationException() : SamplePc.High.Snapshot with { Time = now };

        public IReadOnlyList<ProgramUsage> ReadPrograms()
        {
            ProgramReadings++;
            return SamplePc.High.Programs;
        }

        public void Dispose()
        {
        }
    }
}
