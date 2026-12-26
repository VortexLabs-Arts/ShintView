using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed partial class AiCard(LocalModel model, long totalMemory) : ObservableObject
{
    public LocalModel Model { get; } = model;

    public AiFit Fit { get; } = model.FitFor(totalMemory);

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

    public string Opinion => !IsUsable ? ReasonOf(Model.Problem) : Texts.Current[Fit switch
    {
        AiFit.Good => "ai.fit.good",
        AiFit.Heavy => "ai.fit.heavy",
        _ => "ai.fit.tooheavy",
    }];

    public AlertLevel OpinionLevel => Fit switch
    {
        AiFit.Good => AlertLevel.Calm,
        AiFit.Heavy => AlertLevel.Watch,
        _ => AlertLevel.High,
    };

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public void Translate() => OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));

    public override string ToString() => string.Join(", ", new[] { Name, Facts, Opinion, State }.Where(text => text is not null));

    private static string ReasonOf(AiProblem problem) => Texts.Current[problem switch
    {
        AiProblem.Online => "ai.problem.online",
        AiProblem.NotProvenLocal => "ai.problem.unproven",
        AiProblem.NoTools => "ai.problem.tools",
        _ => "ai.problem.text",
    }];
}

public sealed record SoftwareRow(AiSoftware Software, SoftwareState State)
{
    public string Name => AiChoiceViewModel.NameOf(Software);

    public string StateText => Texts.Current[State switch
    {
        SoftwareState.Running => "ai.software.running",
        SoftwareState.Closed => "ai.software.closed",
        SoftwareState.Locked => "ai.software.locked",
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
    private readonly Action<LocalModel> _connect;
    private AiSearch _search = new([], [], []);
    private CancellationTokenSource? _trial;
    private Task _searching = Task.CompletedTask;

    public AiChoiceViewModel(
        AssistantServices services,
        Func<DialogViewModel, Task<bool>> ask,
        Func<(long Total, long Free)> memory,
        Action<LocalModel> connect,
        Action<AcceptedAction> remember)
    {
        _ai = services.Ai;
        _ask = ask;
        _memory = memory;
        _connect = connect;
        Suggestion = _ai.Suggestion is { } suggestion
            ? new SuggestionViewModel(suggestion, services, ask, memory, SearchAsync, remember)
            : null;
        State = PageState.Loading;
    }

    public SuggestionViewModel? Suggestion { get; }

    public bool HasSuggestion => Suggestion is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing), nameof(FindsModels), nameof(NeedsSuggestion))]
    public partial bool IsSearching { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing), nameof(FindsModels), nameof(NeedsSuggestion))]
    public partial IReadOnlyList<AiCard> Cards { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NothingTitle), nameof(NothingText))]
    public partial IReadOnlyList<SoftwareRow> Software { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTrying), nameof(TrialText), nameof(HasTrialFailed))]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial TrialState Trial { get; private set; }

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

    public bool FindsNothing => Cards.Count == 0 && !IsSearching;

    public bool HasOnlyClosedSoftware => _search.HasOnlyClosedSoftware;

    public bool NeedsSuggestion => FindsNothing && !HasOnlyClosedSoftware;

    public string NothingTitle => Text[HasOnlyClosedSoftware ? "ai.closed.title" : "ai.none.title"];

    public string NothingText => Text[HasOnlyClosedSoftware ? "ai.closed.text" : "ai.none.text"];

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

    public bool NeedsStudioHelp => _search.Software.Any(found => found is { Software: AiSoftware.LmStudio, State: SoftwareState.Closed });

    public static string NameOf(AiSoftware software) => software switch
    {
        AiSoftware.Ollama => "Ollama",
        AiSoftware.LmStudio => "LM Studio",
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
        Suggestion?.Translate();
        base.OnLanguageChanged();
    }

    private async Task SearchOnceAsync()
    {
        IsSearching = true;
        Trial = TrialState.None;
        try
        {
            _search = await _ai.FindAsync(Address.Length > 0 ? Address : null, CancellationToken.None);
        }
        catch (IOException)
        {
            _search = new([], [], []);
        }

        Software = [.. _search.Software.Select(found => new SoftwareRow(found.Software, found.State))];
        var kept = Suggestion?.HasJustInstalled == true ? null : Selected?.Model ?? Connected;
        var total = _memory().Total;
        var cards = _search.Models
            .Select(model => new AiCard(model, total))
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
        IsSearching = false;
        State = PageState.Ready;
        Suggestion?.Refresh(_search);
        OnPropertyChanged(nameof(HasLoneFiles));
        OnPropertyChanged(nameof(LoneFilesText));
        OnPropertyChanged(nameof(NeedsStudioHelp));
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
        try
        {
            var result = await _ai.TryAsync(card.Model, trial.Token);
            Trial = result switch
            {
                AiTrial.Passed => TrialState.None,
                AiTrial.CannotUseTools => TrialState.CannotUseTools,
                _ => TrialState.NoAnswer,
            };
            if (result == AiTrial.Passed)
            {
                Connected = card.Model;
                _connect(card.Model);
            }
        }
        catch (OperationCanceledException)
        {
            Trial = TrialState.None;
        }
        finally
        {
            _trial = null;
        }
    }

    public Task<bool> AcceptsMemoryAsync(LocalModel model) => AcceptsWeightAsync(new AiCard(model, long.MaxValue));

    private async Task<bool> AcceptsWeightAsync(AiCard card)
    {
        var (_, free) = _memory();
        var isTooHeavy = card.Fit == AiFit.TooHeavy;
        if (card.Model.IsLoaded || (!isTooHeavy && free >= card.Model.MemoryNeeded))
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
        await _ai.OpenAsync(row.Software);
        await SearchAsync();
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
