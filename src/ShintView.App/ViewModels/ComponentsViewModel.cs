using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public enum AnalysisNews
{
    Finished,
    Unchanged,
}

public sealed record PartFacts(string? Title, IReadOnlyList<DialogFact> Facts)
{
    public bool HasTitle => Title is not null;
}

public sealed partial class PartRow(PartKind kind) : ObservableObject
{
    public PartKind Kind { get; } = kind;

    public string Icon => Kind switch
    {
        PartKind.Drives => "Icon.Disk",
        PartKind.Screens => "Icon.Screen",
        _ => $"Icon.{Kind}",
    };

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Sentence { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFacts))]
    public partial IReadOnlyList<PartFacts> Groups { get; set; } = [];

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial bool HasProblem { get; set; }

    public bool HasFacts => Groups.Count > 0;

    public PcPart? Part { get; set; }

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;
}

public sealed partial class ComponentsViewModel : PageViewModel
{
    public static readonly TimeSpan LongestCheck = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan MessageTime = TimeSpan.FromSeconds(3);

    private readonly IHardware _hardware;
    private readonly AnalysisServices _services;
    private readonly AnalysisLimit _limit;
    private readonly Dictionary<PartKind, Task<PcPart?>> _readings = [];
    private ComponentsAnalysis? _analysis;
    private bool _isLoaded;

    public ComponentsViewModel(IHardware hardware, AnalysisServices services)
    {
        _hardware = hardware;
        _services = services;
        _limit = new AnalysisLimit(services.Clock);
        Rows = [.. Enum.GetValues<PartKind>().Where(kind => kind <= PartKind.Windows).Select(kind => new PartRow(kind))];
        Steps = [.. Enum.GetValues<PartKind>().Select(kind => new CheckStep(kind))];
        State = PageState.Empty;
    }

    public event Action<AnalysisNews>? Told;

    public ComponentsAnalysis? Analysis
    {
        get
        {
            if (!_isLoaded)
            {
                _isLoaded = true;
                _analysis = _services.File.Load();
            }

            return _analysis;
        }
    }

    public IReadOnlyList<PartRow> Rows { get; }

    public IReadOnlyList<CheckStep> Steps { get; }

    public double DonePercent => 100.0 * Steps.Count(step => step.IsDone) / Steps.Count;

    [ObservableProperty]
    public partial IReadOnlyList<CheckGroup> Groups { get; private set; } = [];

    [ObservableProperty]
    public partial string Headline { get; private set; } = "";

    [ObservableProperty]
    public partial string Date { get; private set; } = "";

    [ObservableProperty]
    public partial AlertLevel Level { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message), nameof(HasMessage))]
    private partial string? MessageKey { get; set; }

    public string? Message => MessageKey is { } key ? Text[key] : null;

    public bool HasMessage => MessageKey is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial bool WasCopied { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyText))]
    public partial bool CopyFailed { get; private set; }

    public string CopyText => Text[WasCopied ? "components.copied" : CopyFailed ? "components.copy.failed" : "components.copy"];

    public string Sheet => string.Join("\n\n", Rows.Select(row => string.Join(
        '\n',
        [
            $"{row.Name}{Text["components.colon"]} {row.Sentence}",
            .. row.Groups.SelectMany(group => (string[])
            [
                .. group.HasTitle ? (string[])[$"  {group.Title}"] : [],
                .. group.Facts.Select(fact => $"  - {fact.Label}{Text["components.colon"]} {fact.Value}"),
            ]),
        ])));

    public async Task CopyAsync(Func<string, Task> copy)
    {
        try
        {
            await copy(Sheet);
            WasCopied = true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            System.Diagnostics.Trace.TraceError("The sheet cannot be copied: {0}", error);
            CopyFailed = true;
        }

        await Task.Delay(MessageTime);
        WasCopied = false;
        CopyFailed = false;
    }

    public void Open()
    {
        if (!IsLoading)
        {
            Show();
        }
    }

    protected override void OnLanguageChanged()
    {
        foreach (var step in Steps)
        {
            step.Translate();
        }

        Open();
        base.OnLanguageChanged();
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task AnalyzeAsync(CancellationToken stop)
    {
        if (!_limit.TryStart())
        {
            await PauseAsync();
            return;
        }

        MessageKey = null;
        foreach (var step in Steps)
        {
            step.IsDone = false;
        }

        OnPropertyChanged(nameof(DonePercent));
        State = PageState.Loading;
        var isFinished = false;
        try
        {
            var parts = (await Task.WhenAll(Steps.Select(step => ReadAsync(step, stop)))).OfType<PcPart>().ToArray();
            isFinished = parts.Length > 0;
            if (isFinished)
            {
                _isLoaded = true;
                _analysis = new ComponentsAnalysis(_services.Clock.GetLocalNow(), parts);
                _services.File.Save(_analysis);
            }
            else
            {
                MessageKey = "components.failed";
            }
        }
        catch (OperationCanceledException)
        {
            MessageKey = "components.stopped";
        }

        Show();
        if (isFinished)
        {
            Told?.Invoke(AnalysisNews.Finished);
        }
    }

    [RelayCommand]
    private void Erase()
    {
        if (_services.File.Erase())
        {
            _analysis = null;
            MessageKey = AnalyzeCommand.IsRunning ? "components.pause" : null;
            Show();
        }
        else
        {
            MessageKey = "components.erase.failed";
        }
    }

    private async Task PauseAsync()
    {
        MessageKey = Analysis is null ? "components.pause" : "components.unchanged";
        if (Analysis is not null)
        {
            Told?.Invoke(AnalysisNews.Unchanged);
        }

        await Task.Delay(AnalysisLimit.Period, _services.Clock);
        MessageKey = null;
    }

    private async Task<PcPart?> ReadAsync(CheckStep step, CancellationToken stop)
    {
        PcPart? part = null;
        try
        {
            if (!_readings.TryGetValue(step.Kind, out var reading) || reading.IsCompleted)
            {
                reading = _readings[step.Kind] = _hardware.ReadAsync(step.Kind);
            }

            part = await reading.WaitAsync(LongestCheck, _services.Clock, stop);
        }
        catch (Exception error) when (error is not (OutOfMemoryException or OperationCanceledException))
        {
            System.Diagnostics.Trace.TraceError("{0} cannot be read: {1}", step.Kind, error);
        }

        stop.ThrowIfCancellationRequested();
        step.IsDone = true;
        OnPropertyChanged(nameof(DonePercent));
        return part;
    }

    private void Show()
    {
        if (Analysis is not { } analysis)
        {
            State = PageState.Empty;
            return;
        }

        var checks = PcChecks.Of(analysis).Select(check => new CheckRow(check, analysis, _services.Pages)).ToLookup(row => row.Result);
        Groups =
        [
            .. new[]
            {
                (Key: "check.group.watch", Result: CheckResult.Watch),
                (Key: "check.group.good", Result: CheckResult.Good),
                (Key: "check.group.unknown", Result: CheckResult.Unknown),
            }.Where(group => checks[group.Result].Any()).Select(group => new CheckGroup(Text[group.Key], [.. checks[group.Result]])),
        ];
        Headline = CheckText.Headline(checks[CheckResult.Watch].Count());
        Level = checks[CheckResult.Watch].Select(row => row.Level).DefaultIfEmpty().Max();
        var unknown = checks[CheckResult.Unknown].Count();
        Date = unknown == 0
            ? CheckText.Date(analysis)
            : $"{CheckText.Date(analysis)} · {(unknown == 1 ? Text["components.unknown.one"] : Text.Format("components.unknown.many", ("count", Texts.Format.Count(unknown))))}";
        foreach (var row in Rows)
        {
            row.Part = analysis.Find(row.Kind);
            PartText.Describe(row);
        }

        State = PageState.Ready;
    }
}
