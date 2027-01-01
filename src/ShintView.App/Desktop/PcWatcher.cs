using System.Diagnostics;
using Avalonia.Threading;
using ShintView.App.ViewModels;
using ShintView.Core.Alerts;
using ShintView.Core.Measures;
using ShintView.Core.Services;

namespace ShintView.App.Desktop;

public sealed class PcWatcher(IPcMeter meter, ShellViewModel shell, WidgetViewModel widget) : IDisposable
{
    private const int FailuresBeforeMessage = 3;
    private const int SecondsBetweenProgramsInBackground = 5;
    private const long BytesBetweenCleanings = 8 << 20;
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);

    private readonly RuleEngine _rules = new();
    private readonly AlertCenter _alerts = new();
    private readonly MeasureHistory _history = new();
    private readonly SlowdownRecorder _slowdowns = shell.Past?.Recorder ?? new();
    private readonly CancellationTokenSource _stopping = new();
    private IReadOnlyList<ProgramUsage> _programs = [];
    private int _secondsWithoutPrograms = SecondsBetweenProgramsInBackground;
    private int _failures;
    private long _createdAtLastCleaning;
    private volatile bool _isWindowOpen;
    private Verdict _verdict = Verdict.Fine;

    public event Action<Diagnosis, SystemSnapshot>? Alerted;

    public event Action<SystemSnapshot, Verdict>? Judged;

    public bool IsWindowOpen
    {
        get => _isWindowOpen;
        set
        {
            _isWindowOpen = value;
            if (value)
            {
                ShowOnScreen();
            }
        }
    }

    public void Start() => _ = Task.Run(RunAsync);

    public (SystemSnapshot? Snapshot, IReadOnlyList<ProgramUsage>? Programs) Read(DateTime now)
    {
        try
        {
            CleanMemory();
            var snapshot = meter.ReadSystem(now);
            if (!_isWindowOpen && ++_secondsWithoutPrograms < SecondsBetweenProgramsInBackground)
            {
                return (snapshot, null);
            }

            _secondsWithoutPrograms = 0;
            var programs = meter.ReadPrograms();
            if (_isWindowOpen)
            {
                shell.Pictures.Prepare(programs.Select(program => program.Id));
            }

            return (snapshot, programs);
        }
        catch (Exception error)
        {
            Trace.TraceError("The PC was not read: {0}", error);
            return (null, null);
        }
    }

    // With a big processor cache, .NET waits for tens of megabytes before it cleans: a widget open all day would keep them.
    private void CleanMemory()
    {
        if (_isWindowOpen)
        {
            _createdAtLastCleaning = 0;
            return;
        }

        var created = GC.GetTotalAllocatedBytes();
        if (created - _createdAtLastCleaning >= BytesBetweenCleanings)
        {
            _createdAtLastCleaning = created;
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }

    public void Show(SystemSnapshot? snapshot, IReadOnlyList<ProgramUsage>? programs)
    {
        if (snapshot is null)
        {
            if (++_failures >= FailuresBeforeMessage)
            {
                shell.Home.State = PageState.Failed;
                shell.Programs.State = PageState.Failed;
            }

            return;
        }

        _failures = 0;
        _programs = programs ?? _programs;
        _history.Add(snapshot);
        _verdict = _rules.Judge(snapshot, _programs, shell.Preferences.Thresholds);
        if (_slowdowns.Add(snapshot.Time, _verdict, _programs, snapshot.MemoryTotal))
        {
            _ = shell.Past?.KeepSlowdownsAsync();
        }

        Judged?.Invoke(snapshot, _verdict);
        if (_alerts.Check(_verdict, snapshot.Time, shell.Preferences.IsQuietNow()) is { } alert)
        {
            Alerted?.Invoke(alert, snapshot);
        }

        if (shell.Preferences.ShowsWidget)
        {
            var greediest = ProgramRanking.Greediest(_programs, snapshot.MemoryTotal, 1);
            widget.Show(snapshot, _verdict, greediest.Count > 0 ? greediest[0] : null, _history);
        }

        if (IsWindowOpen)
        {
            ShowOnScreen();
        }
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private void ShowOnScreen()
    {
        if (_history.Count > 0)
        {
            shell.Home.Show(_history[^1], _verdict, _programs, _history);
            shell.Home.Show(_slowdowns.Past);
            shell.Programs.Show(_programs);
        }
    }

    private async Task RunAsync()
    {
        var stopping = _stopping.Token;
        using var timer = new PeriodicTimer(Pace);
        try
        {
            do
            {
                var (snapshot, programs) = Read(DateTime.Now);
                try
                {
                    await Dispatcher.UIThread.InvokeAsync(() => Show(snapshot, programs), DispatcherPriority.Background, stopping);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    Trace.TraceError("The measures were not shown: {0}", error);
                }
            }
            while (await timer.WaitForNextTickAsync(stopping));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
