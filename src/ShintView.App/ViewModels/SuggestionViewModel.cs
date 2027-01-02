using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public enum SuggestionState
{
    Offered,
    AlreadyHere,
    TooHeavy,
    NeedsSoftware,
    Installing,
    Cancelled,
    Cut,
    NoSpace,
    NoLongerFollowed,
}

public sealed partial class SuggestionViewModel(
    SuggestedAi suggestion,
    AssistantServices services,
    Func<DialogViewModel, Task<bool>> ask,
    Func<Task> searchAgain,
    Action<AcceptedAction> remember) : ObservableObject
{
    private const long SpaceKeptFree = 2L << 30;
    private static readonly TimeSpan SilenceAllowed = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan LookPace = TimeSpan.FromSeconds(5);
    private static readonly Uri OllamaPage = new("https://ollama.com/download");

    private AiSoftware? _software;
    private bool _hasClosedSoftware;
    private CancellationTokenSource? _install;
    private DateTimeOffset _lastProgress;

    private static Core.Languages.Localizer Text => Texts.Current;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(CanInstall), nameof(IsInstalling), nameof(IsAlreadyHere), nameof(NeedsSoftware), nameof(Problem), nameof(HasProblem), nameof(InstallText), nameof(ShowsFacts))]
    public partial SuggestionState State { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial double Percent { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem), nameof(HasProblem))]
    public partial bool IsStillMissing { get; private set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Opinion), nameof(OpinionLevel), nameof(HasOpinion), nameof(Why))]
    public partial AiFit? Fit { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Why))]
    public partial bool IsBest { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Why))]
    public partial bool IsFast { get; private set; }

    public LocalModel Model => suggestion.Model;

    public bool IsTested => suggestion.IsTested;

    public string Level => Text[suggestion.Level switch
    {
        AiLevel.Light => "ai.level.light",
        AiLevel.Balanced => "ai.level.balanced",
        _ => "ai.level.powerful",
    }];

    /// <summary>Nothing is said about this PC before it was looked at.</summary>
    public bool HasOpinion => Fit is not null;

    public string? Opinion => Fit is { } fit ? AiCard.OpinionOf(fit) : null;

    public AlertLevel OpinionLevel => AiCard.LevelOf(Fit ?? AiFit.Good);

    public string? Why => !HasOpinion && suggestion.Level != AiLevel.Light ? null : Text[(IsBest, IsFast) switch
    {
        (true, true) => "ai.level.why.graphics",
        (true, false) => "ai.level.why.light",
        (false, true) => "ai.level.about.fast",
        _ => suggestion.Level == AiLevel.Light ? "ai.level.about.light" : "ai.level.about.slow",
    }];

    public bool HasJustInstalled { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StopText))]
    public partial bool CanCancel { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem), nameof(HasProblem))]
    public partial bool IsStalled { get; private set; }

    public string StopText => Text[CanCancel ? "suggest.cancel" : "suggest.unfollow"];

    public string Name => Model.Name;

    public string Initial => Name[..1];

    public string Download => Texts.Format.Size(Model.Size);

    public string Memory => Texts.Format.Size(Model.MemoryNeeded);

    public bool CanInstall => State is SuggestionState.Offered or SuggestionState.Cancelled or SuggestionState.Cut or SuggestionState.NoSpace
        or SuggestionState.NoLongerFollowed;

    public bool ShowsFacts => State is not SuggestionState.NeedsSoftware;

    public bool IsInstalling => State == SuggestionState.Installing;

    public bool IsAlreadyHere => State == SuggestionState.AlreadyHere;

    public bool NeedsSoftware => State == SuggestionState.NeedsSoftware;

    public string InstallText => Text[State is SuggestionState.Offered ? "suggest.install" : "suggest.again"];

    public string ProgressText => Text.Format(
        "suggest.progress",
        ("percent", Texts.Format.Percent(Percent)),
        ("done", Texts.Format.Size((long)(Model.Size * Percent / 100))),
        ("size", Download));

    public string? Problem => State switch
    {
        SuggestionState.TooHeavy => Text["suggest.tooheavy"],
        SuggestionState.Cancelled => Text["suggest.cancelled"],
        SuggestionState.Cut => Text["suggest.cut"],
        SuggestionState.NoLongerFollowed => Text["suggest.unfollowed"],
        SuggestionState.Installing when IsStalled => Text["suggest.stalled"],
        SuggestionState.NeedsSoftware when IsStillMissing => Text["suggest.missing"],
        SuggestionState.NoSpace => Text.Format("suggest.nospace", ("size", Texts.Format.Size(Model.Size + SpaceKeptFree))),
        _ => null,
    };

    public bool HasProblem => Problem is not null;

    public bool Is(LocalModel model) => suggestion.Is(model);

    public bool Is(SuggestedAi? other) => suggestion == other;

    public override string ToString() => string.Join(", ", new[] { Level, Name, Opinion, IsBest ? Text["ai.level.best"] : null }.Where(text => text is not null));

    public void Translate() => OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));

    public void Refresh(AiSearch search, PcStrength pc, bool isBest)
    {
        Fit = AiAdvice.FitFor(Model, pc);
        IsFast = AiAdvice.IsFast(Model, pc);
        IsBest = isBest;
        _software = search.Software.FirstOrDefault(found => found.State == SoftwareState.Running && suggestion.IdFor(found.Software) is not null)?.Software;
        _hasClosedSoftware = !search.HasOpenSoftware
            && search.Software.Any(found => found.State == SoftwareState.Closed && suggestion.IdFor(found.Software) is not null);
        if (IsInstalling)
        {
            return;
        }

        var isHere = search.Models.Any(model => Is(model) && model.Problem == AiProblem.None);
        if (isHere)
        {
            State = SuggestionState.AlreadyHere;
        }
        else if (Fit == AiFit.TooHeavy)
        {
            State = SuggestionState.TooHeavy;
        }
        else if (State is SuggestionState.AlreadyHere or SuggestionState.TooHeavy || (NeedsSoftware && (_software is not null || _hasClosedSoftware)))
        {
            State = SuggestionState.Offered;
        }
    }

    [RelayCommand]
    private async Task InstallAsync()
    {
        if (_software is not { } software)
        {
            if (_hasClosedSoftware)
            {
                await ask(new DialogViewModel(Text["suggest.closed.title"], Text["suggest.closed.text"], Text["dialog.understood"]));
            }
            else
            {
                State = SuggestionState.NeedsSoftware;
            }

            return;
        }

        var free = services.Ai.FreeSpaceFor(software);
        if (free < Model.Size + SpaceKeptFree)
        {
            State = SuggestionState.NoSpace;
            return;
        }

        var softwareName = AiChoiceViewModel.NameOf(software);
        if (!await ask(new DialogViewModel(
            Text.Format("suggest.confirm.title", ("name", Name)),
            Text.Format("suggest.confirm.text", ("software", softwareName)),
            Text["suggest.confirm"],
            Text["dialog.cancel"])
        {
            Facts =
            [
                new(Text["suggest.download"], Download),
                new(Text["suggest.free"], Texts.Format.Size(free)),
                new(Text["suggest.by"], softwareName),
            ],
        }))
        {
            return;
        }

        remember(new AcceptedAction(DateTime.Now, AcceptedKind.Installed, Name, Model.Size));
        using var install = new CancellationTokenSource();
        _install = install;
        Percent = 0;
        CanCancel = software == AiSoftware.Ollama;
        State = SuggestionState.Installing;
        NoteProgress();
        if (!CanCancel)
        {
            _ = WatchSilenceAsync(install.Token);
        }

        try
        {
            var result = await services.Ai.InstallAsync(suggestion, software, new Progress<double>(Follow), install.Token);
            State = result switch
            {
                AiInstall.Done => SuggestionState.AlreadyHere,
                AiInstall.NoSpace => SuggestionState.NoSpace,
                _ => SuggestionState.Cut,
            };
            if (result == AiInstall.Done)
            {
                HasJustInstalled = true;
                await searchAgain();
                HasJustInstalled = false;
            }
        }
        catch (OperationCanceledException)
        {
            State = CanCancel ? SuggestionState.Cancelled : SuggestionState.NoLongerFollowed;
        }
        finally
        {
            _install = null;
            await install.CancelAsync();
        }
    }

    private void Follow(double percent)
    {
        if (percent > Percent)
        {
            Percent = percent;
            NoteProgress();
        }
    }

    private void NoteProgress()
    {
        _lastProgress = services.Clock.GetUtcNow();
        IsStalled = false;
    }

    // LM Studio keeps answering when its download is blocked: only the time without progress tells.
    private async Task WatchSilenceAsync(CancellationToken end)
    {
        while (!end.IsCancellationRequested)
        {
            await Task.Delay(LookPace, services.Clock, end).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            IsStalled = !end.IsCancellationRequested && services.Clock.GetUtcNow() - _lastProgress >= SilenceAllowed;
        }
    }

    [RelayCommand]
    private void KeepWaiting() => NoteProgress();

    [RelayCommand]
    private void Cancel() => _install?.Cancel();

    [RelayCommand]
    private void LearnMore() => services.Browser.Open(suggestion.Page);

    [RelayCommand]
    private void OpenOllamaPage() => services.Browser.Open(OllamaPage);

    [RelayCommand]
    private async Task ResumeAsync()
    {
        await searchAgain();
        IsStillMissing = NeedsSoftware;
        if (!NeedsSoftware)
        {
            await InstallAsync();
        }
    }
}
