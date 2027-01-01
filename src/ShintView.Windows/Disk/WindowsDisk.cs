using System.Collections.Concurrent;
using System.Runtime.Versioning;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Windows.Programs;
using Windows.Win32;

namespace ShintView.Windows.Disk;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WindowsDisk(string memoryFolder, ProtectedScan protectedScan, TimeProvider? clock = null) : IDiskActions
{
    private static readonly TimeSpan DatePrecision = TimeSpan.FromSeconds(2);
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, PastScan?> _past = new();

    public static IReadOnlyList<DiskDrive> Drives => [.. DriveInfo.GetDrives().Select(Describe).OfType<DiskDrive>()];

    public Task<IReadOnlyList<DiskDrive>> FindDrivesAsync() => Task.Run(() => Drives);

    internal static string DownloadsFolder
    {
        get
        {
            var answer = PInvoke.SHGetKnownFolderPath(PInvoke.FOLDERID_Downloads, 0, null, out var path);
            using (path)
            {
                return answer.Succeeded
                    ? path.DangerousValue.ToString()
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
        }
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    public Task<DiskTree> ScanAsync(
        DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation) => Task.Run(
        () =>
        {
            var tree = readsProtected ? protectedScan.Run(drive, progress, cancellation) : FolderScan.Run(drive, progress, cancellation);
            Remember(tree, $"{drive.Root[0]}-{SerialOf(drive.Root):X8}-{(readsProtected ? "all" : "normal")}.scan", cancellation);
            return tree;
        },
        cancellation);

    public Task<FoundItems> FindAsync(
        DiskTree tree, DiskFilter filter, IProgress<double> progress, CancellationToken cancellation) =>
        Task.Run(() => Find(tree, filter, progress, cancellation), cancellation);

    public Task<RecycleResult> RecycleAsync(string path, IReadOnlyList<string> otherCopies, FoundItem? expected = null) => Task.Run(async () =>
    {
        var answer = RecycleGuard.Check(path, out var item);
        if (answer != RecycleResult.Done)
        {
            return answer;
        }

        if (expected is not null && !IsUnchanged(item.Path, expected))
        {
            return RecycleResult.Changed;
        }

        return otherCopies.Count > 0 && !otherCopies.Any(copy => RecycleGuard.RealPath(copy) != item.Path && DuplicateFinder.AreSame(copy, item.Path))
            ? RecycleResult.LastCopy
            : await RecycleBin.MoveAsync(item);
    });

    public unsafe void ShowInFolder(string path)
    {
        if (PInvoke.SHParseDisplayName(path, null, out var item, 0).Succeeded)
        {
            PInvoke.SHOpenFolderAndSelectItems(item, 0, null, 0);
            PInvoke.ILFree(item);
        }
    }

    public Task<UninstallResult> UninstallAsync(string applicationId) => Task.Run(() => InstalledPrograms.Uninstall(applicationId));

    public Task<IReadOnlyList<FoundItem>> FindApplicationsAsync() => Task.Run(InstalledPrograms.All);

    public Task<IReadOnlySet<string>> FindInstalledAsync() => Task.Run(() => InstalledPrograms.Ids);

    public Task<ProtectedPlaces> FindProtectedAsync() => Task.Run(RecycleGuard.Places);

    public Task<IReadOnlyList<Leftover>> FindLeftoversAsync(FoundItem application) => Task.Run(() =>
        InstalledPrograms.Ids.Contains(application.ApplicationId ?? "")
            ? []
            : LeftoverFinder.Find(application, InstalledPrograms.EveryName(), RecycleGuard.PlacesOfSettings, CanGo));

    private static bool CanGo(string folder) =>
        RecycleGuard.Check(folder, out var item) == RecycleResult.Done && item.Path.Equals(folder, StringComparison.OrdinalIgnoreCase);

    private static DiskDrive? Describe(DriveInfo drive)
    {
        try
        {
            return drive.DriveType is DriveType.Fixed or DriveType.Removable && drive.IsReady
                ? new DiskDrive(drive.Name, drive.VolumeLabel, drive.TotalSize - drive.TotalFreeSpace, drive.TotalSize)
                {
                    IsNtfs = drive.DriveFormat == "NTFS",
                    Serial = SerialOf(drive.Name),
                }
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsUnchanged(string path, FoundItem expected)
    {
        var file = new FileInfo(path);
        return file.Exists && expected.Modified is { } date && (file.LastWriteTimeUtc - date).Duration() <= DatePrecision;
    }

    private static uint SerialOf(string root) =>
        PInvoke.GetVolumeInformation(root, null, out var serial, out _, out _, null) ? serial : 0;

    private FoundItems Find(DiskTree tree, DiskFilter filter, IProgress<double> progress, CancellationToken cancellation) => filter switch
    {
        DiskFilter.Largest => new(DiskFinder.Largest(tree)),
        DiskFilter.LargeAndOld => new(DiskFinder.LargeAndOld(tree, Now)),
        DiskFilter.Downloads => new(DiskFinder.Inside(tree, DownloadsFolder)),
        DiskFilter.Duplicates => new(DuplicateFinder.Find(tree, RecycleGuard.Places(), progress, cancellation)),
        DiskFilter.Applications => new(InstalledPrograms.On(tree)),
        DiskFilter.Grown => FindGrown(tree),
        _ => new([]),
    };

    private FoundItems FindGrown(DiskTree tree) => _past.GetValueOrDefault(tree.Name(DiskTree.Root)) is { } past
        ? new(
            [.. ScanMemory.Grown(tree, past).Select(grown => DiskFinder.Describe(tree, grown.Node) with { Growth = grown.Growth })],
            past.Time)
        : new([]);

    private void Remember(DiskTree tree, string name, CancellationToken cancellation)
    {
        var path = Path.Combine(memoryFolder, name);
        var past = ScanMemory.Load(path);
        cancellation.ThrowIfCancellationRequested();
        _past[tree.Name(DiskTree.Root)] = past;
        if (ScanMemory.IsWorthReplacing(past, Now))
        {
            try
            {
                ScanMemory.Save(path, tree, Now, cancellation);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.TraceWarning("The scan was not remembered: {0}", error.Message);
            }
        }
    }
}
