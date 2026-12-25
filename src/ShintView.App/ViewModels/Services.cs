using ShintView.Core.Alerts;
using ShintView.Core.Disk;

namespace ShintView.App.ViewModels;

public interface IProgramActions
{
    Task<bool> CloseAsync(string programId, CancellationToken cancellation);

    Task ForceCloseAsync(string programId, CancellationToken cancellation);
}

public sealed record DiskDrive(string Root, string Label, long Used, long Total);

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

public sealed record FoundItem(string Name, string Location, long Size, DateTime? Modified, FileCategory Category, string? ApplicationId = null);

public interface IDiskActions
{
    IReadOnlyList<DiskDrive> Drives { get; }

    Task<DiskTree> ScanAsync(DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation);

    Task<IReadOnlyList<FoundItem>> FindAsync(DiskTree tree, DiskFilter filter, CancellationToken cancellation);

    Task RecycleAsync(string path, CancellationToken cancellation);

    void ShowInFolder(string path);

    void Uninstall(string applicationId);
}

public interface ISoundPlayer
{
    void Play(AlertSound sound, double volume);
}

public sealed record AppServices(IProgramActions Programs, IDiskActions Disk, ISoundPlayer Sounds);
