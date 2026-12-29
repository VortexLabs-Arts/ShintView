using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using ShintView.Core.Disk;
using ShintView.Core.Services;
using ShintView.Windows.Disk;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class SystemDriveTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _memory = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_memory))
        {
            Directory.Delete(_memory, recursive: true);
        }
    }

    [Fact]
    public async Task TheSystemDriveIsReadWithAndWithoutRights()
    {
        var disk = new WindowsDisk(
            _memory, new ProtectedScan(Places.Scanner, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Places.Scanner)))));
        var drive = WindowsDisk.Drives.Single(drive => drive.Root == @"C:\");
        output.WriteLine($"{drive.Used / 1e9:0.0} GB used for Windows");

        var whole = await Scan("With rights", true);
        var normal = await Scan("Without rights, first time", false);
        await Scan("Without rights, second time", false);

        foreach (var node in whole.Children(DiskTree.Root).ToArray().Take(16))
        {
            var other = normal.Find(whole.FullPath(node));
            output.WriteLine(
                $"{whole.Size(node) / 1e9,8:0.00} GB, {(other is { } seen ? normal.Size(seen) / 1e9 : 0),6:0.00} GB without rights: {whole.Name(node)}");
        }

        foreach (var (name, sort) in new[] { ("dll", DiskSort.Size), ("windows", DiskSort.Date), ("a_", DiskSort.Name) })
        {
            var watch = Stopwatch.StartNew();
            var found = new FileSearch(null, IsOld: false, name) { IncludesFolders = true }
                .In(whole, DateTime.UtcNow, DiskOrder.BiggestFirst.Press(sort), CancellationToken.None);
            output.WriteLine($"« {name} » by {sort}: {found.Total:N0} found in {watch.ElapsedMilliseconds} ms");
            Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        }

        Assert.InRange((double)whole.Size(DiskTree.Root) / drive.Used, 0.95, 1.02);
        Assert.InRange((double)normal.Size(DiskTree.Root) / drive.Used, 0.8, 1.02);
        Assert.Empty(Process.GetProcessesByName("ShintView.Scanner"));

        async Task<DiskTree> Scan(string name, bool readsProtected)
        {
            var watch = Stopwatch.StartNew();
            var steps = new Steps(watch);
            var tree = await disk.ScanAsync(drive, readsProtected, steps, TestContext.Current.CancellationToken);
            output.WriteLine($"{name}: {tree.Count:N0} elements in {watch.Elapsed.TotalSeconds:0.0} s, {tree.Size(DiskTree.Root) / 1e9:0.0} GB seen");
            output.WriteLine($"   first news after {steps.First.TotalSeconds:0.0} s, reading until {steps.Last.TotalSeconds:0.0} s, then sorting and remembering");
            return tree;
        }
    }

    private sealed class Steps(Stopwatch watch) : IProgress<ScanProgress>
    {
        public TimeSpan First { get; private set; }

        public TimeSpan Last { get; private set; }

        public void Report(ScanProgress value)
        {
            Last = watch.Elapsed;
            First = First == TimeSpan.Zero ? Last : First;
        }
    }
}
