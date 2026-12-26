namespace ShintView.Core.Assistant;

public enum AssistantTopic
{
    Slowness,
    Memory,
    Processor,
    Space,
    OldFiles,
    Duplicates,
    Growth,
    Startup,
    Recycle,
    CloseProgram,
    OffTopic,
}

public sealed record AssistantReply(AssistantTopic Topic)
{
    public string? Sentence { get; init; }

    public bool WasSentenceRemoved { get; init; }

    public IReadOnlyList<int> Items { get; init; } = [];
}

public enum AcceptedKind
{
    Recycled,
    Closed,
    StartupOff,
    StartupOn,
    Installed,
}

public sealed record AcceptedAction(DateTime Time, AcceptedKind Kind, string Name, long? Size = null);
