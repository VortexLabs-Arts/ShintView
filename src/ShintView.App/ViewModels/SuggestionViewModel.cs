using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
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
}

public sealed partial class SuggestionViewModel(
    SuggestedAi suggestion,
    AssistantServices services,
    Func<DialogViewModel, Task<bool>> ask,
    Func<(long Total, long Free)> memory,
    Func<Task> searchAgain,
    Action<AcceptedAction> remember) : ObservableObject
{
    private const long SpaceKeptFree = 2L << 30;
    private static readonly Uri OllamaPage = new("https://ollama.com/download");

    private AiSoftware? _software;
    private bool _hasClosedSoftware;
    private CancellationTokenSource? _install;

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

    public LocalModel Model => suggestion.Model;

    public bool HasJustInstalled { get; private set; }

    [ObservableProperty]
    public partial bool CanCancel { get; private set; }

    public string Name => Model.Name;

    public string Initial => Name[..1];

    public string Download => Texts.Format.Size(Model.Size);

    public string Memory => Texts.Format.Size(Model.MemoryNeeded);

    public bool CanInstall => State is SuggestionState.Offered or SuggestionState.Cancelled or SuggestionState.Cut or SuggestionState.NoSpace;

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
        SuggestionState.NeedsSoftware when IsStillMissing => Text["suggest.missing"],
        SuggestionState.NoSpace => Text.Format("suggest.nospace", ("size", Texts.Format.Size(Model.Size + SpaceKeptFree))),
        _ => null,
    };

    public bool HasProblem => Problem is not null;

    public bool Is(LocalModel model) => suggestion.Is(model);

    public void Translate() => OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));

    public void Refresh(AiSearch search)
    {
        _software = search.Software.FirstOrDefault(found => found.State == SoftwareState.Running && suggestion.IdFor(found.Software) is not null)?.Software;
        _hasClosedSoftware = search.HasOnlyClosedSoftware;
        if (IsInstalling)
        {
            return;
        }

        var isHere = search.Models.Any(model => Is(model) && model.Problem == AiProblem.None);
        if (isHere)
        {
            State = SuggestionState.AlreadyHere;
        }
        else if (Model.FitFor(memory().Total) == AiFit.TooHeavy)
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
        try
        {
            var result = await services.Ai.InstallAsync(software, new Progress<double>(percent => Percent = percent), install.Token);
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
            State = SuggestionState.Cancelled;
        }
        finally
        {
            _install = null;
        }
    }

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
