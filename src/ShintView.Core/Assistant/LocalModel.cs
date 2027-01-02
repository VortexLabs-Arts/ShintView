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
    private static readonly Uri Ministral = new("https://ollama.com/library/ministral-3");

    public static IReadOnlyList<SuggestedAi> All { get; } =
    [
        new(new LocalModel("ministral-3:3b", "Ministral 3 3B", AiSoftware.Ollama, 2_953_840_808, 4_130_920_129), Ministral)
        {
            LmStudioId = "mistralai/ministral-3-3b",
            IsTested = true,
        },
        new(new LocalModel("ministral-3:8b", "Ministral 3 8B", AiSoftware.Ollama, 6_022_236_616, 7_659_575_308), Ministral)
        {
            Level = AiLevel.Balanced,
            LmStudioId = "mistralai/ministral-3-8b",
            IsTested = true,
        },
        new(new LocalModel("gemma4:12b", "Gemma 4 12B", AiSoftware.Ollama, 8_021_618_941, 9_958_864_982), new Uri("https://ollama.com/library/gemma4"))
        {
            Level = AiLevel.Powerful,
            LmStudioId = "google/gemma-4-12b",
            IsTested = true,
        },
    ];

    public AiLevel Level { get; init; }

    public string? LmStudioId { get; init; }

    /// <summary>True only with 90 % of right answers and no wrong action in the tests with Ollama, as written in docs/DEVELOPPEMENT.md.</summary>
    public bool IsTested { get; init; }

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
