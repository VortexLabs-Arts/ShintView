namespace ShintView.Core.Assistant;

public enum AiSoftware
{
    Ollama,
    LmStudio,
    Bionic,
    Jan,
    Gpt4All,
    AnythingLlm,
    Msty,
    Other,
}

public enum SoftwareState
{
    Missing,
    Unused,
    Closed,
    Locked,
    Running,
}

public enum AiProblem
{
    None,
    Online,
    NotProvenLocal,
    NoTools,
    NotForText,
    SoftwareClosed,
    SoftwareUnused,
}

public enum AiFit
{
    Good,
    Heavy,
    TooHeavy,
}

public sealed record LocalModel(string Id, string Name, AiSoftware Software, long Size, long MemoryNeeded)
{
    public AiProblem Problem { get; init; }

    public bool IsLoaded { get; init; }

    public bool CanThink { get; init; }

    public Uri? Address { get; init; }

    public AiFit FitFor(long totalMemory) => ((double)MemoryNeeded / totalMemory) switch
    {
        <= 0.4 => AiFit.Good,
        <= 0.7 => AiFit.Heavy,
        _ => AiFit.TooHeavy,
    };
}

public sealed record SoftwareFound(AiSoftware Software, SoftwareState State);

public sealed record AiSearch(
    IReadOnlyList<SoftwareFound> Software, IReadOnlyList<LocalModel> Models, IReadOnlyList<string> LoneFiles)
{
    public bool HasOnlyClosedSoftware =>
        Software.Any(found => found.State == SoftwareState.Closed) && !HasOpenSoftware;

    public bool HasOpenSoftware => Software.Any(found => found.State == SoftwareState.Running);
}

public sealed record SuggestedAi(LocalModel Model, Uri Page)
{
    public static readonly SuggestedAi Tested = new(
        new LocalModel("ministral-3:3b", "Ministral 3 3B", AiSoftware.Ollama, 2_953_840_808, 4_130_920_129),
        new Uri("https://ollama.com/library/ministral-3")) { LmStudioId = "mistralai/ministral-3-3b" };

    public string? LmStudioId { get; init; }

    public string? IdFor(AiSoftware software) => software switch
    {
        AiSoftware.Ollama => Model.Id,
        AiSoftware.LmStudio => LmStudioId,
        _ => null,
    };

    public bool Is(LocalModel model) => model.Id == IdFor(model.Software == AiSoftware.Bionic ? AiSoftware.LmStudio : model.Software);
}

public sealed record ChosenAi(AiSoftware Software, string Id, string Name)
{
    public string? Address { get; init; }

    public bool IsValid => Id is { Length: > 0 } && Name is { Length: > 0 } && Enum.IsDefined(Software)
        && (Address is null || LocalAddress.TryRead(Address, out _));

    public bool Is(LocalModel model) => model.Software == Software && model.Id == Id;
}
