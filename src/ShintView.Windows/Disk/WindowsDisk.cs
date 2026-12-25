using System.Collections.Concurrent;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using Windows.Win32;

namespace ShintView.Windows.Disk;

public sealed class WindowsDisk(string memoryFolder, TimeProvider? clock = null) : IDiskActions
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, PastScan?> _past = new();

    public IReadOnlyList<DiskDrive> Drives =>
    [
        .. DriveInfo.GetDrives()
            .Where(drive => drive.DriveType is DriveType.Fixed or DriveType.Removable && drive.IsReady)
            .Select(drive => new DiskDrive(drive.Name, drive.VolumeLabel, drive.TotalSize - drive.TotalFreeSpace, drive.TotalSize)),
    ];

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    public Task<DiskTree> ScanAsync(
        DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation) => Task.Run(
        () =>
        {
            var tree = readsProtected ? throw new IOException() : FolderScan.Run(drive, progress, cancellation);
            Remember(tree, $"{drive.Root[0]}-{(readsProtected ? "all" : "normal")}.scan");
            return tree;
        },
        cancellation);

    public Task<FoundItems> FindAsync(
        DiskTree tree, DiskFilter filter, IProgress<double> progress, CancellationToken cancellation) =>
        Task.Run(() => Find(tree, filter, progress, cancellation), cancellation);

    public Task<RecycleResult> RecycleAsync(string path, IReadOnlyList<string> otherCopies) => throw new IOException();

    public unsafe void ShowInFolder(string path)
    {
        if (PInvoke.SHParseDisplayName(path, null, out var item, 0).Succeeded)
        {
            PInvoke.SHOpenFolderAndSelectItems(item, 0, null, 0);
            PInvoke.ILFree(item);
        }
    }

    public bool Uninstall(string applicationId) => throw new IOException();

    private static string DownloadsFolder()
    {
        PInvoke.SHGetKnownFolderPath(PInvoke.FOLDERID_Downloads, 0, null, out var path).ThrowOnFailure();
        using (path)
        {
            return path.DangerousValue.ToString();
        }
    }

    private FoundItems Find(DiskTree tree, DiskFilter filter, IProgress<double> progress, CancellationToken cancellation) => filter switch
    {
        DiskFilter.Largest => new(DiskFinder.Largest(tree)),
        DiskFilter.LargeAndOld => new(DiskFinder.LargeAndOld(tree, Now)),
        DiskFilter.Downloads => new(DiskFinder.Inside(tree, DownloadsFolder())),
        DiskFilter.Duplicates => new(DuplicateFinder.Find(tree, progress, cancellation)),
        DiskFilter.Grown => FindGrown(tree),
        _ => new([]),
    };

    private FoundItems FindGrown(DiskTree tree) => _past.GetValueOrDefault(tree.Name(DiskTree.Root)) is { } past
        ? new(
            [.. ScanMemory.Grown(tree, past).Select(grown => DiskFinder.Describe(tree, grown.Node) with { Growth = grown.Growth })],
            past.Time)
        : new([]);

    private void Remember(DiskTree tree, string name)
    {
        var path = Path.Combine(memoryFolder, name);
        var past = ScanMemory.Load(path);
        _past[tree.Name(DiskTree.Root)] = past;
        if (ScanMemory.IsWorthReplacing(past, Now))
        {
            try
            {
                ScanMemory.Save(path, tree, Now);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.TraceWarning("The scan was not remembered: {0}", error.Message);
            }
        }
    }
}
