using ShintView.Core.Alerts;
using ShintView.Core.Disk;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;

namespace ShintView.Core.Services;

public interface IPcMeter : IDisposable
{
    SystemSnapshot? ReadSystem(DateTime now);

    IReadOnlyList<ProgramUsage> ReadPrograms();
}

public interface IProgramActions
{
    Task<bool> CloseAsync(string programId, CancellationToken cancellation);

    Task ForceCloseAsync(string programId, CancellationToken cancellation);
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

    public bool IsEstimated { get; init; }

    public long? Growth { get; init; }

    public CopyOf? Copy { get; init; }
}

public sealed record FoundItems(IReadOnlyList<FoundItem> Items, DateTime? ComparedWith = null);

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

    Task<RecycleResult> RecycleAsync(string path, IReadOnlyList<string> otherCopies);

    void ShowInFolder(string path);

    Task<UninstallResult> UninstallAsync(string applicationId);

    Task<IReadOnlySet<string>> FindInstalledAsync();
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
    Task<PcPart?> ReadAsync(PartKind kind);
}

public sealed record AppServices(IProgramActions Programs, IDiskActions Disk, ISoundPlayer Sounds, IProgramIcons Icons, IUpdates Updates, IHardware Hardware);
