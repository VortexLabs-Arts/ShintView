using ShintView.Core.Alerts;
using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public sealed class SamplePrograms : IProgramActions
{
    public bool ClosesNicely { get; set; } = true;

    public List<string> Asked { get; } = [];

    public List<string> Forced { get; } = [];

    public Task<bool> CloseAsync(string programId, CancellationToken cancellation)
    {
        Asked.Add(programId);
        return Task.FromResult(ClosesNicely);
    }

    public Task ForceCloseAsync(string programId, CancellationToken cancellation)
    {
        Forced.Add(programId);
        return Task.CompletedTask;
    }
}

public sealed class SampleDiskActions(params DiskDrive[] drives) : IDiskActions
{
    public IReadOnlyList<DiskDrive> Drives { get; } = drives.Length > 0 ? drives : [SampleDisk.Main];

    public TaskCompletionSource<DiskTree>? PendingScan { get; set; }

    public ScanProgress? Progress { get; set; }

    public List<string> Recycled { get; } = [];

    public List<bool> Scans { get; } = [];

    public async Task<DiskTree> ScanAsync(
        DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        Scans.Add(readsProtected);
        if (Progress is { } reached)
        {
            progress.Report(reached);
        }

        return PendingScan is { } pending ? await pending.Task.WaitAsync(cancellation) : SampleDisk.Tree;
    }

    public Task<IReadOnlyList<FoundItem>> FindAsync(DiskTree tree, DiskFilter filter, CancellationToken cancellation)
    {
        IEnumerable<int> files = Enumerable.Range(1, tree.Count - 1)
            .Where(node => !tree.IsFolder(node))
            .OrderByDescending(tree.Size);
        var found = filter switch
        {
            DiskFilter.Largest => files.Take(20),
            DiskFilter.LargeAndOld => files.Where(node =>
                tree.Size(node) > 1L << 30 && tree.Modified(node) < SamplePc.Now.AddYears(-1)),
            DiskFilter.Downloads => files.Where(node => tree.FolderPath(node).EndsWith("Downloads", StringComparison.Ordinal)),
            _ => [],
        };
        IReadOnlyList<FoundItem> items =
        [
            .. found.Select(node => new FoundItem(
                tree.Name(node), tree.FolderPath(node), tree.Size(node), tree.Modified(node), tree.Category(node))),
        ];
        return Task.FromResult(items);
    }

    public Task RecycleAsync(string path, CancellationToken cancellation)
    {
        Recycled.Add(path);
        return Task.CompletedTask;
    }

    public void ShowInFolder(string path)
    {
    }

    public void Uninstall(string applicationId)
    {
    }
}

public sealed class SampleIcons : IProgramIcons
{
    public IconPixels? Load(string programId) => null;
}

public sealed class SampleSounds : ISoundPlayer
{
    public List<(AlertSound Sound, double Volume)> Played { get; } = [];

    public void Play(AlertSound sound, double volume) => Played.Add((sound, volume));
}
