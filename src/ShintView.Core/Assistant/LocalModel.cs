namespace ShintView.Core.Assistant;

public enum AiSoftware
{
    Ollama,
    LmStudio,
    Other,
}

public enum SoftwareState
{
    Missing,
    Closed,
    Running,
}

public enum AiProblem
{
    None,
    Online,
    NotProvenLocal,
    NoTools,
    NotForText,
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
        Software.Any(found => found.State == SoftwareState.Closed) && Software.All(found => found.State != SoftwareState.Running);
}

public sealed record SuggestedAi(LocalModel Model, Uri Page);
