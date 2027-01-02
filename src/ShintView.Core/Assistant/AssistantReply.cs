using ShintView.Core.Disk;
using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public enum AssistantTopic
{
    Slowness,
    PastSlowness,
    Memory,
    Processor,
    Explain,
    Space,
    Files,
    OldFiles,
    Duplicates,
    Growth,
    Startup,
    Bin,
    Scan,
    ReadEverything,
    Recycle,
    CloseProgram,
    Uninstall,
    StartupOn,
    StartupOff,
    Setting,
    Components,
    FreeSpace,
    SecurityCheck,
    Changes,
    Updates,
    Applications,
    AiInUse,
    Security,
    Unsure,
    OffTopic,
}

public enum AiSetting
{
    Light,
    Dark,
    SoundsOn,
    SoundsOff,
    WidgetOn,
    WidgetOff,
}

public sealed record AiSubject(string Name)
{
    public string Name { get; init; } = PlainName.Of(Name);

    public string? ProgramId { get; init; }

    public StartupEntry? Startup { get; init; }

    public string? ApplicationId { get; init; }

    public string? Publisher { get => field ?? Startup?.Publisher; init; }

    public string? Folder { get; init; }

    public long Memory { get; init; }
}

public sealed record AiQuestion(string Text, string Language, IReadOnlyList<AiSubject> Subjects);

public sealed record AssistantReply(AssistantTopic Topic)
{
    public AiSubject? Subject { get; init; }

    public FileSearch? Files { get; init; }

    public AiSetting? Setting { get; init; }

    public int? Count { get; init; }

    public bool NeedsSubject => Topic is AssistantTopic.Explain or AssistantTopic.CloseProgram or AssistantTopic.Uninstall
        or AssistantTopic.StartupOn or AssistantTopic.StartupOff;

    public bool ActsOnThePc => Topic is AssistantTopic.ReadEverything or AssistantTopic.Recycle or AssistantTopic.CloseProgram
        or AssistantTopic.Uninstall or AssistantTopic.StartupOn or AssistantTopic.StartupOff or AssistantTopic.Setting;
}

public enum AcceptedKind
{
    Recycled,
    Closed,
    StartupOff,
    StartupOn,
    Installed,
    Uninstalled,
    Setting,
    ReadEverything,
    StartupAdded,
}

public sealed record AcceptedAction(DateTime Time, AcceptedKind Kind, string Name, long? Size = null);
