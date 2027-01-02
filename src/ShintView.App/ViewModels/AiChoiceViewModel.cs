using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class AiCard(LocalModel model, PcStrength pc) : ObservableObject
{
    public LocalModel Model { get; } = model;

    public AiFit Fit { get; } = AiAdvice.FitFor(model, pc);

    public string Name => Model.Name;

    public string Initial => Name[..1];

    public bool IsUsable => Model.Problem == AiProblem.None;

    public string Software => AiChoiceViewModel.NameOf(Model.Software);

    public string Facts => Texts.Current.Format(
        "ai.facts",
        ("software", Software),
        ("size", Texts.Format.Size(Model.Size)),
        ("memory", Texts.Format.Size(Model.MemoryNeeded)));

    public string? State => !IsUsable ? null : Texts.Current[Model.IsLoaded ? "ai.state.loaded" : "ai.state.ready"];

    public bool IsFast { get; } = AiAdvice.IsFast(model, pc);

    public string Opinion => !IsUsable ? ReasonOf() : OpinionOf(Fit);

    public AlertLevel OpinionLevel => LevelOf(Fit);

    public static string OpinionOf(AiFit fit) => Texts.Current[fit switch
    {
        AiFit.Good => "ai.fit.good",
        AiFit.Heavy => "ai.fit.heavy",
        _ => "ai.fit.tooheavy",
    }];

    public static AlertLevel LevelOf(AiFit fit) => fit switch
    {
        AiFit.Good => AlertLevel.Calm,
        AiFit.Heavy => AlertLevel.Watch,
        _ => AlertLevel.High,
    };

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public void Translate() => OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));

    public override string ToString() => string.Join(", ", new[] { Name, Facts, Opinion, State }.Where(text => text is not null));

    private string ReasonOf() => Texts.Current.Format(Model.Problem switch
    {
        AiProblem.Online => "ai.problem.online",
        AiProblem.NotProvenLocal => "ai.problem.unproven",
        AiProblem.NoTools => "ai.problem.tools",
        AiProblem.SoftwareClosed => "ai.problem.closed",
        AiProblem.SoftwareUnused => "ai.problem.unused",
        _ => "ai.problem.text",
    }, ("software", Software));
}

public sealed record SoftwareRow(AiSoftware Software, SoftwareState State)
{
    public string Name => AiChoiceViewModel.NameOf(Software);

    public string StateText => Texts.Current[State switch
    {
        SoftwareState.Running => "ai.software.running",
        SoftwareState.Closed => "ai.software.closed",
        SoftwareState.Locked => "ai.software.locked",
        SoftwareState.Unused => "ai.software.unused",
        _ => "ai.software.missing",
    }];

    public bool CanOpen => State == SoftwareState.Closed;

    public string OpenLabel => Texts.Current.Format("ai.software.open", ("software", Name));

    public override string ToString() => $"{Name}, {StateText}";
}

public enum TrialState
{
    None,
    Running,
    NoAnswer,
    CannotUseTools,
}

public sealed partial class AiChoiceViewModel : PageViewModel
{
    private readonly ILocalAi _ai;
    private readonly Func<DialogViewModel, Task<bool>> _ask;
    private readonly Func<(long Total, long Free)> _memory;
    private readonly Func<Task<long>> _graphics;
    private readonly Action<LocalModel> _connect;
    private AiSearch _search = new([], [], []);
    private PcStrength _pc = new(long.MaxValue, 0);
    private bool _hasChosenLevel;
    private CancellationTokenSource? _trial;
    private Task _searching = Task.CompletedTask;

    public AiChoiceViewModel(
        AssistantServices services,
        Func<DialogViewModel, Task<bool>> ask,
        Func<(long Total, long Free)> memory,
        Func<Task<long>> graphics,
        Action<LocalModel> connect,
        Action<AcceptedAction> remember)
    {
        _ai = services.Ai;
        _ask = ask;
        _memory = memory;
        _graphics = graphics;
        _connect = connect;
        Suggestions = [.. _ai.Suggestions.Select(suggestion => new SuggestionViewModel(suggestion, services, ask, SearchAsync, remember))];
        Suggestion = Suggestions is [var first, ..] ? first : null;
        Suggestion?.IsSelected = true;
        foreach (var suggestion in Suggestions)
        {
            suggestion.PropertyChanged += (_, change) => Follow(suggestion, change.PropertyName);
        }

        State = PageState.Loading;
    }

    public IReadOnlyList<SuggestionViewModel> Suggestions { get; }

    /// <summary>The level shown in detail.</summary>
    [ObservableProperty]
    public partial SuggestionViewModel? Suggestion { get; private set; }

    public bool CanChangeLevel => Suggestion?.IsInstalling != true;

    public bool HasSuggestion => Suggestion is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing), nameof(FindsModels), nameof(NeedsSuggestion))]
    public partial bool IsSearching { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing), nameof(FindsModels), nameof(CanChoose), nameof(NeedsSuggestion), nameof(NothingTitle), nameof(NothingText))]
    public partial IReadOnlyList<AiCard> Cards { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NothingTitle), nameof(NothingText))]
    public partial IReadOnlyList<SoftwareRow> Software { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTrying), nameof(TrialText), nameof(HasTrialFailed))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial TrialState Trial { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOpeningText))]
    public partial string? OpeningText { get; private set; }

    public bool HasOpeningText => OpeningText is not null;

    [ObservableProperty]
    public partial bool ShowsAdvanced { get; set; }

    [ObservableProperty]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    public partial bool IsAddressRefused { get; private set; }

    [ObservableProperty]
    public partial LocalModel? Connected { get; set; }

    public AiCard? Selected => Cards.FirstOrDefault(card => card.IsSelected);

    public int UsableCount => Cards.Count(card => card.IsUsable);

    public bool FindsModels => Cards.Count > 0;

    public bool CanChoose => UsableCount > 0;

    public bool FindsNothing => !IsSearching && (Cards.Count == 0 || (!CanChoose && !_search.HasOpenSoftware));

    public bool HasOnlyClosedSoftware => _search.HasOnlyClosedSoftware;

    public bool NeedsSuggestion => FindsNothing && !HasOnlyClosedSoftware;

    public string NothingTitle => Text[HasOnlyClosedSoftware ? "ai.closed.title" : FindsModels ? "ai.unusable.title" : "ai.none.title"];

    public string NothingText => Text[
        HasOnlyClosedSoftware ? "ai.closed.text" : FindsModels ? "ai.unusable.text" : HasSuggestion ? "ai.none.text" : "ai.none.how"];

    public bool IsTrying => Trial == TrialState.Running;

    public bool HasTrialFailed => Trial is TrialState.NoAnswer or TrialState.CannotUseTools;

    public string TrialText => Trial switch
    {
        TrialState.Running => Text.Format("ai.trial", ("name", Selected?.Name ?? "")),
        TrialState.NoAnswer => Text.Format("ai.trial.silent", ("name", Selected?.Name ?? "")),
        TrialState.CannotUseTools => Text.Format("ai.trial.tools", ("name", Selected?.Name ?? "")),
        _ => "",
    };

    public bool HasLoneFiles => _search.LoneFiles.Count > 0;

    public string LoneFilesText => _search.LoneFiles is [{ } first, ..]
        ? Text.Format("ai.lone", ("file", first))
        : "";

    public bool NeedsStudioHelp => StateOf(AiSoftware.LmStudio) == SoftwareState.Closed;

    public bool NeedsBionicHelp => StateOf(AiSoftware.Bionic) == SoftwareState.Closed;

    public bool HasTwoStudios => StateOf(AiSoftware.LmStudio) == SoftwareState.Running && StateOf(AiSoftware.Bionic) == SoftwareState.Running;

    public bool HasLockedSoftware => LockedSoftware is not null;

    public string LockedText => Text.Format("ai.locked", ("software", LockedSoftware is { } locked ? NameOf(locked.Software) : ""));

    private SoftwareState? StateOf(AiSoftware software) => _search.Software.FirstOrDefault(found => found.Software == software)?.State;

    private SoftwareFound? LockedSoftware => _search.Software.FirstOrDefault(found => found.State == SoftwareState.Locked);

    public static string NameOf(AiSoftware software) => software switch
    {
        AiSoftware.Ollama => "Ollama",
        AiSoftware.LmStudio => "LM Studio",
        AiSoftware.Bionic => "Bionic",
        AiSoftware.Jan => "Jan",
        AiSoftware.Gpt4All => "GPT4All",
        AiSoftware.AnythingLlm => "AnythingLLM",
        AiSoftware.Msty => "Msty",
        _ => Text["ai.software.other"],
    };

    public Task SearchAsync() => _searching.IsCompleted ? _searching = SearchOnceAsync() : _searching;

    protected override void OnLanguageChanged()
    {
        foreach (var card in Cards)
        {
            card.Translate();
        }

        Software = [.. _search.Software.Select(found => new SoftwareRow(found.Software, found.State))];
        foreach (var suggestion in Suggestions)
        {
            suggestion.Translate();
        }

        base.OnLanguageChanged();
    }

    private void Follow(SuggestionViewModel suggestion, string? property)
    {
        if (property == nameof(SuggestionViewModel.IsSelected) && suggestion.IsSelected)
        {
            _hasChosenLevel = true;
            Suggestion = suggestion;
            foreach (var other in Suggestions.Where(other => other != suggestion))
            {
                other.IsSelected = false;
            }
        }

        OnPropertyChanged(nameof(CanChangeLevel));
    }

    private async Task SearchOnceAsync()
    {
        IsSearching = true;
        Trial = TrialState.None;
        var graphics = _graphics();
        try
        {
            _search = await _ai.FindAsync(Address.Length > 0 ? Address : null, CancellationToken.None);
        }
        catch (IOException)
        {
            _search = new([], [], []);
        }
        finally
        {
            _pc = new PcStrength(_memory().Total, await graphics);
            IsSearching = false;
        }

        Software = [.. _search.Software.Select(found => new SoftwareRow(found.Software, found.State))];
        var kept = Suggestion?.HasJustInstalled == true ? null : Selected?.Model ?? Connected;
        var cards = _search.Models
            .Select(model => new AiCard(model, _pc))
            .OrderBy(card => !card.IsUsable)
            .ThenBy(card => card.Fit)
            .ToArray();
        foreach (var card in cards)
        {
            card.PropertyChanged += (_, _) => ConnectCommand.NotifyCanExecuteChanged();
        }

        var usable = cards.Where(card => card.IsUsable).ToArray();
        if ((usable.FirstOrDefault(card => kept is null ? Suggestion?.HasJustInstalled == true && Suggestion.Is(card.Model) : card.Model.Id == kept.Id)
            ?? (usable.Length == 1 ? usable[0] : null)) is { } selected)
        {
            selected.IsSelected = true;
        }

        Cards = cards;
        State = PageState.Ready;
        var best = AiAdvice.Best(_ai.Suggestions, _pc);
        foreach (var suggestion in Suggestions)
        {
            suggestion.Refresh(_search, _pc, suggestion.Is(best));
        }

        if (!_hasChosenLevel && CanChangeLevel && Suggestions.FirstOrDefault(suggestion => suggestion.IsBest) is { } advised)
        {
            advised.IsSelected = true;
            _hasChosenLevel = false;
        }

        OnPropertyChanged(nameof(HasLoneFiles));
        OnPropertyChanged(nameof(LoneFilesText));
        OnPropertyChanged(nameof(NeedsStudioHelp));
        OnPropertyChanged(nameof(NeedsBionicHelp));
        OnPropertyChanged(nameof(HasTwoStudios));
        OnPropertyChanged(nameof(HasLockedSoftware));
        OnPropertyChanged(nameof(LockedText));
        ConnectCommand.NotifyCanExecuteChanged();
    }

    private bool CanConnect() => Selected is not null && !IsTrying;

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        if (Selected is not { } card || !await AcceptsWeightAsync(card))
        {
            return;
        }

        using var trial = new CancellationTokenSource();
        _trial = trial;
        Trial = TrialState.Running;
        var ending = TrialState.NoAnswer;
        try
        {
            var result = await _ai.TryAsync(card.Model, trial.Token);
            ending = result switch
            {
                AiTrial.Passed => TrialState.None,
                AiTrial.CannotUseTools => TrialState.CannotUseTools,
                _ => TrialState.NoAnswer,
            };
            Trial = ending;
            if (result == AiTrial.Passed)
            {
                Connected = card.Model;
                _connect(card.Model);
            }
        }
        catch (OperationCanceledException)
        {
            ending = TrialState.None;
        }
        finally
        {
            Trial = ending;
            _trial = null;
        }
    }

    public async Task<bool> AcceptsMemoryAsync(LocalModel model)
    {
        if (model.IsLoaded)
        {
            await SearchAsync();
            model = _search.Models.FirstOrDefault(other => other.Id == model.Id && other.Software == model.Software) ?? model with { IsLoaded = false };
        }

        return await AcceptsWeightAsync(new AiCard(model, _pc with { Memory = long.MaxValue }));
    }

    private async Task<bool> AcceptsWeightAsync(AiCard card)
    {
        var (_, free) = _memory();
        var isTooHeavy = card.Fit == AiFit.TooHeavy;
        if (card.Model.IsLoaded || card.IsFast || (!isTooHeavy && free >= card.Model.MemoryNeeded))
        {
            return true;
        }

        return await _ask(new DialogViewModel(
            Text.Format(isTooHeavy ? "ai.heavy.title" : "ai.tight.title", ("name", card.Name)),
            Text[isTooHeavy ? "ai.heavy.text" : "ai.tight.text"],
            Text["ai.tight.confirm"],
            Text["dialog.cancel"])
        {
            Facts =
            [
                new(Text["ai.memory.needed"], Format.Size(card.Model.MemoryNeeded)),
                new(Text["ai.memory.free"], Format.Size(free)),
            ],
        });
    }

    [RelayCommand]
    private void StopTrial() => _trial?.Cancel();

    [RelayCommand]
    private Task SearchAgainAsync() => SearchAsync();

    [RelayCommand]
    private async Task OpenSoftwareAsync(SoftwareRow row)
    {
        OpeningText = Text.Format("ai.opening", ("software", row.Name));
        var isOpen = await _ai.OpenAsync(row.Software);
        await SearchAsync();
        OpeningText = !isOpen && row.Software == AiSoftware.Ollama ? Text["ai.opening.silent"] : null;
    }

    [RelayCommand]
    private void ToggleAdvanced() => ShowsAdvanced = !ShowsAdvanced;

    [RelayCommand]
    private Task UseAddressAsync()
    {
        IsAddressRefused = !LocalAddress.TryRead(Address, out _);
        return IsAddressRefused ? Task.CompletedTask : SearchAsync();
    }
}
