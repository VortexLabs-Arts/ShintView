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

    public Task<bool> ForceCloseAsync(string programId, CancellationToken cancellation)
    {
        Forced.Add(programId);
        return Task.FromResult(true);
    }
}

public sealed class SampleDiskActions(params DiskDrive[] drives) : IDiskActions
{
    public IReadOnlyList<DiskDrive> Drives { get; set; } = drives.Length > 0 ? drives : [SampleDisk.Main];

    public Task<IReadOnlyList<DiskDrive>> FindDrivesAsync() => Task.FromResult(Drives);

    public List<string> ScannedRoots { get; } = [];

    public TaskCompletionSource? PendingRecycle { get; set; }

    public TaskCompletionSource<DiskTree>? PendingScan { get; set; }

    public ScanProgress? Progress { get; set; }

    public TimeSpan Pace { get; set; }

    public List<string> Recycled { get; } = [];

    public List<bool> Scans { get; } = [];

    public int ScansNow { get; private set; }

    public int MostScansAtOnce { get; private set; }

    public TaskCompletionSource? PendingEnd { get; set; }

    public async Task<DiskTree> ScanAsync(
        DiskDrive drive, bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        Scans.Add(readsProtected);
        ScannedRoots.Add(drive.Root);
        MostScansAtOnce = Math.Max(MostScansAtOnce, ++ScansNow);
        try
        {
            return await ReadAsync(readsProtected, progress, cancellation);
        }
        finally
        {
            if (PendingEnd is { } end)
            {
                await end.Task;
            }

            ScansNow--;
        }
    }

    private async Task<DiskTree> ReadAsync(bool readsProtected, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        if (readsProtected && !CanReadProtected)
        {
            throw RefusesRights ? new OperationCanceledException() : new IOException();
        }

        if (Progress is { } reached)
        {
            progress.Report(reached);
        }

        for (var percent = 0; percent < 100 && Pace > TimeSpan.Zero; percent += 5)
        {
            progress.Report(new ScanProgress(percent * 6_800, percent));
            await Task.Delay(Pace / 20, cancellation);
        }

        return PendingScan is { } pending ? await pending.Task.WaitAsync(cancellation) : SampleDisk.Build();
    }

    public TaskCompletionSource? PendingSearch { get; set; }

    public RecycleResult RecycleResult { get; set; }

    public bool CanReadProtected { get; set; } = true;

    public bool RefusesRights { get; set; }

    public UninstallResult UninstallResult { get; set; }

    public HashSet<string> NoLongerInstalled { get; } = [];

    public List<string> Uninstalled { get; } = [];

    public List<IReadOnlyList<string>> OtherCopies { get; } = [];

    private static readonly string[] Applications =
        ["Baldur's Gate 3", "Hogwarts Legacy", "Adobe Photoshop 2025", "Microsoft Office", "Blender 4.5"];

    public List<FoundItem> MoreApplications { get; } = [];

    public List<DiskFilter> Searches { get; } = [];

    public async Task<FoundItems> FindAsync(
        DiskTree tree, DiskFilter filter, IProgress<double> progress, CancellationToken cancellation)
    {
        Searches.Add(filter);
        if (PendingSearch is { } pending)
        {
            await pending.Task.WaitAsync(cancellation);
        }

        return filter switch
        {
            DiskFilter.Largest => new(DiskFinder.Largest(tree)),
            DiskFilter.LargeAndOld => new(DiskFinder.LargeAndOld(tree, SamplePc.Now)),
            DiskFilter.Downloads => new(DiskFinder.Inside(tree, @"C:\Users\Camille\Downloads")),
            DiskFilter.Duplicates => new(
            [
                Copy(1, 1, 2, "Users", "Camille", "Videos", "Mariage Léa et Tom.mov"),
                Copy(1, 2, 2, "Users", "Camille", "Downloads", "Mariage Léa et Tom (1).mov"),
                Copy(2, 1, 2, "Users", "Camille", "Pictures", "Camera", "IMG_001.jpg") with { Size = 102 << 20 },
                Copy(2, 2, 2, "Users", "Camille", "Downloads", "IMG_001 (1).jpg") with { Size = 102 << 20 },
            ]),
            DiskFilter.Applications => new(
            [
                Application("Baldur's Gate 3", FileCategory.Games, 75, "Program Files (x86)", "Steam", "steamapps", "common", "Baldurs Gate 3"),
                Application("Hogwarts Legacy", FileCategory.Games, 210, "Program Files (x86)", "Steam", "steamapps", "common", "Hogwarts Legacy"),
                Application("Adobe Photoshop 2025", FileCategory.Applications, 300, "Program Files", "Adobe"),
                Application("Microsoft Office", FileCategory.Applications, 640, "Program Files", "Microsoft Office") with { IsEstimated = true },
                Application("Blender 4.5", FileCategory.Applications, 45, "Program Files", "Blender") with { Size = 0 },
                .. MoreApplications,
            ]),
            DiskFilter.Grown => new(
                [Grown(9.1, "Users", "Camille", "AppData", "Local"), Grown(6.4, "Users", "Camille", "Videos", "Captures")],
                SamplePc.Now.AddDays(-12)),
            _ => new([]),
        };

        FoundItem Item(params string[] path) => DiskFinder.Describe(tree, SampleDisk.Find(tree, path));

        FoundItem Copy(int group, int number, int count, params string[] path) =>
            Item(path) with { Copy = new CopyOf(group, number, count) };

        FoundItem Application(string name, FileCategory category, int days, params string[] path) => Item(path) with
        {
            Name = name,
            Location = tree.FullPath(SampleDisk.Find(tree, path)),
            Category = category,
            Modified = SamplePc.Now.AddDays(-days),
            ApplicationId = name,
        };

        FoundItem Grown(double gigabytes, params string[] path) => Item(path) with { Growth = (long)(gigabytes * (1L << 30)) };
    }

    public async Task<RecycleResult> RecycleAsync(string path, IReadOnlyList<string> otherCopies, FoundItem? expected = null)
    {
        if (PendingRecycle is { } pending)
        {
            await pending.Task;
        }

        if (RecycleResult == RecycleResult.Done)
        {
            Recycled.Add(path);
            OtherCopies.Add(otherCopies);
        }

        return RecycleResult;
    }

    public ProtectedPlaces Places { get; set; } = new(
        Installed.Where(application => application.InstallFolder is not null)
            .Select(application => new ApplicationPlace(application.InstallFolder!, application.Name, IsProven: true)),
        [], [], []);

    public Task<ProtectedPlaces> FindProtectedAsync() => Task.FromResult(Places);

    public void ShowInFolder(string path)
    {
    }

    public Task<UninstallResult> UninstallAsync(string applicationId)
    {
        Uninstalled.Add(applicationId);
        return Task.FromResult(UninstallResult);
    }

    public static IReadOnlyList<FoundItem> Installed { get; } =
    [
        Registered("Hogwarts Legacy", "Warner Bros. Games", @"C:\Program Files (x86)\Steam\steamapps\common\Hogwarts Legacy", "1.0.3", 78.4, 210),
        Registered("Baldur's Gate 3", "Larian Studios", @"C:\Program Files (x86)\Steam\steamapps\common\Baldurs Gate 3", "4.1.1", 61.2, 75),
        Registered("Adobe Photoshop 2025", "Adobe Inc.", @"C:\Program Files\Adobe", "26.1", 4.9, 300),
        Registered("Microsoft Office", "Microsoft Corporation", @"C:\Program Files\Microsoft Office", "16.0.17928", 3.2, 640),
        Registered("Blender 4.2", "Blender Foundation", @"C:\Users\Camille\AppData\Local\Programs\Blender 4.2", "4.2.1", 0.9, 400),
        Registered("Google Chrome", "Google LLC", @"C:\Program Files\Google\Chrome\Application", "133.0.6943.98", 0.7, 9),
        Registered("Discord", "Discord Inc.", @"C:\Users\Camille\AppData\Local\Discord", "1.0.9184", 0.4, 31),
        Registered("Spotify", "Spotify AB", @"C:\Users\Camille\AppData\Roaming\Spotify", "1.2.57", 0.3, 120),
        Registered("Ollama", "Ollama", @"C:\Users\Camille\AppData\Local\Programs\Ollama", "0.5.7", 0.2, 18),
        Registered("HandBrake", null, "", "1.9.0", 0.1, null),
        Registered("Blender 4.5", "Blender Foundation", @"C:\Program Files\Blender", "4.5.0", 0, 45),
    ];

    public bool CannotReadApplications { get; set; }

    public async Task<IReadOnlyList<FoundItem>> FindApplicationsAsync() => CannotReadApplications
        ? throw new IOException()
        : await Task.FromResult<FoundItem[]>([.. Installed.Where(application => !NoLongerInstalled.Contains(application.Name))]);

    private static FoundItem Registered(string name, string? publisher, string folder, string version, double gigabytes, int? days) => new(
        name, folder.Length > 0 ? folder : publisher ?? "", (long)(gigabytes * (1L << 30)), days is { } age ? SamplePc.Now.AddDays(-age) : null, FileCategory.Applications)
    {
        ApplicationId = name,
        Publisher = publisher,
        Version = version,
        Icon = folder.Length > 0 ? $@"{folder}\{name}.exe" : null,
        IsEstimated = gigabytes > 0,
    };

    public Task<IReadOnlySet<string>> FindInstalledAsync() => Task.FromResult<IReadOnlySet<string>>(
        Applications.Concat(Installed.Select(application => application.ApplicationId!)).Except(NoLongerInstalled).ToHashSet());

    public List<Leftover> Leftovers { get; } =
    [
        new(@"C:\Users\Camille\AppData\Roaming\Discord", 412 << 20, LeftoverLink.SameName, MayHoldFiles: false),
        new(@"C:\Users\Camille\AppData\LocalLow\Discord", 3 << 20, LeftoverLink.SameName, MayHoldFiles: true),
    ];

    public Task<IReadOnlyList<Leftover>> FindLeftoversAsync(FoundItem application) => Task.FromResult<IReadOnlyList<Leftover>>([.. Leftovers]);
}

public sealed class SampleIcons : IProgramIcons
{
    private const int Side = 32;

    // A plain disc for the installed applications only.
    public IconPixels? Load(string programId)
    {
        var index = SampleDiskActions.Installed.Index().FirstOrDefault(one => one.Item.Icon == programId, (-1, null!)).Index;
        if (index < 0)
        {
            return null;
        }

        var pixels = new byte[Side * Side * 4];
        for (var place = 0; place < Side * Side; place++)
        {
            var (x, y) = (place % Side - 15.5, place / Side - 15.5);
            pixels[place * 4] = (byte)(60 + (index * 90 % 180));
            pixels[place * 4 + 1] = (byte)(60 + (index * 50 % 130));
            pixels[place * 4 + 2] = (byte)(60 + (index * 130 % 190));
            pixels[place * 4 + 3] = (byte)(255 * Math.Clamp(15.5 - Math.Sqrt((x * x) + (y * y)), 0, 1));
        }

        return new IconPixels(Side, Side, pixels);
    }
}

public sealed class SampleSounds : ISoundPlayer
{
    public List<(AlertSound Sound, double Volume)> Played { get; } = [];

    public void Play(AlertSound sound, double percent) => Played.Add((sound, percent));
}

public sealed class SampleUpdates : IUpdates
{
    public string? Newer { get; set; }

    public int Looks { get; private set; }

    public TaskCompletionSource<bool> Install { get; private set; } = new();

    public IProgress<double>? Progress { get; private set; }

    public TaskCompletionSource? PendingLook { get; set; }

    public async Task<string?> FindAsync()
    {
        Looks++;
        if (PendingLook is { } pending)
        {
            await pending.Task;
        }

        return Newer;
    }

    public CancellationToken Refusal { get; private set; }

    public Task<bool> InstallAsync(IProgress<double> progress, CancellationToken refusal)
    {
        Refusal = refusal;
        Progress = progress;
        Install = new TaskCompletionSource<bool>();
        return Install.Task;
    }
}
