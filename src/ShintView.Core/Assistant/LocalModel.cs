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
        },
        new(new LocalModel("ministral-3:14b", "Ministral 3 14B", AiSoftware.Ollama, 9_082_537_546, 11_178_921_377), Ministral)
        {
            Level = AiLevel.Powerful,
            LmStudioId = "mistralai/ministral-3-14b",
        },
    ];

    public AiLevel Level { get; init; }

    public string? LmStudioId { get; init; }

    /// <summary>True only when this AI passed every question of the tests with ShintView, as said in docs/DEVELOPPEMENT.md.</summary>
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
