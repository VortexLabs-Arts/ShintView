using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;
using ShintView.Core.Past;
using ShintView.Core.Programs;

namespace ShintView.Core.Services;

public interface IPcMeter : IDisposable
{
    SystemSnapshot? ReadSystem(DateTime now);

    IReadOnlyList<ProgramUsage> ReadPrograms();
}

public interface IProgramActions
{
    Task<bool> CloseAsync(string programId, CancellationToken cancellation);

    Task<bool> ForceCloseAsync(string programId, CancellationToken cancellation);
}

public sealed record IconPixels(int Width, int Height, byte[] Bgra);

public interface IProgramIcons
{
    IconPixels? Load(string programId);
}

public sealed record DiskDrive(string Root, string Label, long Used, long Total)
{
    public bool IsNtfs { get; init; } = true;

    public uint Serial { get; init; }
}

public sealed record ScanProgress(int Files, double Percent);

public enum DiskFilter
{
    Everything,
    Largest,
    LargeAndOld,
    Duplicates,
    Applications,
    Downloads,
    Grown,
}

public sealed record CopyOf(int Group, int Number, int Count);

public sealed record FoundItem(string Name, string Location, long Size, DateTime? Modified, FileCategory Category)
{
    public int? Node { get; init; }

    public string? ApplicationId { get; init; }

    public string? Publisher { get; init; }

    public string? InstallFolder => ApplicationId is not null && Location.Contains('\\', StringComparison.Ordinal) ? Location : null;

    public string? Version { get; init; }

    public string? Icon { get; init; }

    public bool IsEstimated { get; init; }

    public long? Growth { get; init; }

    public CopyOf? Copy { get; init; }
}

public sealed record FoundItems(IReadOnlyList<FoundItem> Items, DateTime? ComparedWith = null)
{
    public int Total { get; init; } = Items.Count;
}

public enum RecycleResult
{
    Done,
    Locked,
    NotThere,
    TooBigForTheBin,
    TooLongForTheBin,
    NoBinOnThisDrive,
    InUse,
    LastCopy,
    OnlyOnline,
    Link,
    Changed,
    Erased,
    Refused,
}

public enum UninstallResult
{
    Opened,
    AlreadyOpen,
    Cancelled,
    Failed,
}

public interface IDiskActions
{
    Task<IReadOnlyList<DiskDrive>> FindDrivesAsync();

    Task<DiskTree> ScanAsync(DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation);

    Task<FoundItems> FindAsync(DiskTree tree, DiskFilter filter, IProgress<double> progress, CancellationToken cancellation);

    Task<RecycleResult> RecycleAsync(string path, IReadOnlyList<string> otherCopies, FoundItem? expected = null);

    void ShowInFolder(string path);

    Task<UninstallResult> UninstallAsync(string applicationId);

    Task<IReadOnlyList<FoundItem>> FindApplicationsAsync();

    Task<IReadOnlySet<string>> FindInstalledAsync();

    Task<ProtectedPlaces> FindProtectedAsync();

    /// <summary>The folders that this application surely left. Empty while it is still installed.</summary>
    Task<IReadOnlyList<Leftover>> FindLeftoversAsync(FoundItem application);
}

public interface ISoundPlayer
{
    void Play(AlertSound sound, double percent);
}

public interface IUpdates
{
    Task<string?> FindAsync();

    Task<bool> InstallAsync(IProgress<double> progress, CancellationToken refusal);
}

public interface IHardware
{
    /// <summary>Says through <paramref name="started"/> when the reading really starts: it may wait for its turn.</summary>
    Task<PcPart?> ReadAsync(PartKind kind, IProgress<PartKind>? started = null);
}

public enum WindowsPage
{
    Display,
    Cable,
    Update,
    Drivers,
    Power,
    Security,
    Drives,
    Applications,
    Encryption,
    AccountControl,
    RemoteDesktop,
}

public interface IWindowsPages
{
    void Open(WindowsPage page);
}

public sealed record AnalysisServices(AnalysisFile File, IWindowsPages Pages)
{
    public TimeProvider Clock { get; init; } = TimeProvider.System;
}

public enum AiTrial
{
    Passed,
    NoAnswer,
    CannotUseTools,
}

public enum AiInstall
{
    Done,
    Cut,
    NoSpace,
}

public interface ILocalAi
{
    IReadOnlyList<SuggestedAi> Suggestions { get; }

    Task<AiSearch> FindAsync(string? address, CancellationToken cancellation);

    Task<bool> OpenAsync(AiSoftware software);

    long FreeSpaceFor(AiSoftware software);

    Task<AiTrial> TryAsync(LocalModel model, CancellationToken cancellation);

    Task<AssistantReply?> AskAsync(LocalModel model, AiQuestion question, CancellationToken cancellation);

    Task<AiSentence> SayAsync(LocalModel model, AssistantReply reply, AiFacts facts, CancellationToken cancellation);

    Task ReleaseAsync(LocalModel model);

    Task<AiInstall> InstallAsync(SuggestedAi suggestion, AiSoftware software, IProgress<double> progress, CancellationToken cancellation);
}

public interface IStartupPrograms
{
    Task<IReadOnlyList<StartupEntry>> FindAsync();

    Task ChangeAsync(StartupEntry entry, bool isEnabled);

    Task<IReadOnlyList<StartupApplication>> FindApplicationsAsync();

    Task AddAsync(StartupApplication application);

    Task<RecycleResult> RemoveAsync(StartupEntry entry);

    void OpenWindowsSettings();
}

public interface IProgramCards
{
    Task<ProgramCard> ReadAsync(string programId);

    Task<ProgramCard> FindAsync(string? folder, string? publisher);
}

public interface IRecycleBin
{
    Task<long?> MeasureAsync();

    void Open();
}

public interface IBrowser
{
    void Open(Uri page);
}

public sealed record AssistantServices(
    ILocalAi Ai, IStartupPrograms Startup, IProgramCards Cards, IRecycleBin Bin, IBrowser Browser)
{
    public TimeProvider Clock { get; init; } = TimeProvider.System;
}

public interface IPcInventory
{
    Task<PcInventory> ReadAsync();

    Task<IReadOnlyList<PcChange>> FindUpdatesAsync(DateTime since);
}

public sealed record PastServices(
    IPcInventory Inventory, PastFile<ChangeMemory> Changes, PastFile<IReadOnlyList<Slowdown>> Slowdowns)
{
    public TimeProvider Clock { get; init; } = TimeProvider.System;
}

public interface ISoftwareUpdates
{
    Task<SoftwareSearch> FindAsync();

    Task<SoftwareOutcome> InstallAsync(SoftwareUpdate update);
}

public sealed record AppServices(
    IProgramActions Programs, IDiskActions Disk, ISoundPlayer Sounds, IProgramIcons Icons, IUpdates Updates, IHardware Hardware, AnalysisServices Analysis)
{
    public AssistantServices? Assistant { get; init; }

    public PastServices? Past { get; init; }

    public ISoftwareUpdates? Software { get; init; }
}
