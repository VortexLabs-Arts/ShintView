using System.Diagnostics;
using System.Runtime.InteropServices;
using ShintView.Core.Measures;
using ShintView.Windows.Measures;

namespace ShintView.Windows.Tests;

public sealed partial class MeasureTests(ITestOutputHelper output) : IDisposable
{
    private readonly SystemMeter _meter = new();

    [Fact]
    public void AFullProcessorIsMeasuredAsFull()
    {
        using var load = new TestProgram("processor", $"{Environment.ProcessorCount * 2}");
        Thread.Sleep(2000);
        _meter.ReadSystem(DateTime.Now);
        Thread.Sleep(3000);
        var value = _meter.ReadSystem(DateTime.Now)!.ProcessorPercent;
        output.WriteLine($"Every core busy: {value:0.0} %");
        Assert.InRange(value, 90, 100);
    }

    [Fact]
    public void TheMemoryTakenByAProgramIsSeen()
    {
        var before = WaitForStableMemory();
        SystemSnapshot after;
        using (var load = new TestProgram("memory", "800"))
        {
            Thread.Sleep(4000);
            after = _meter.ReadSystem(DateTime.Now)!;
            var windows = MemoryUsedForWindows();
            output.WriteLine($"Memory used: {windows >> 20} MB for Windows, {after.MemoryUsed >> 20} MB for ShintView");
            Assert.InRange(after.MemoryUsed, windows - (50L << 20), windows + (50L << 20));
            var program = Find(load);
            output.WriteLine($"Program: {program.MemoryBytes / 1024 / 1024} MB");
            Assert.InRange(program.MemoryBytes / 1024d / 1024, 795, 860);
        }

        // Windows can free the memory of something else meanwhile: the readings before and after the program are averaged.
        var closed = WaitForStableMemory();
        var megabytes = (after.MemoryUsed - ((before.MemoryUsed + closed.MemoryUsed) / 2)) / 1024d / 1024;
        output.WriteLine($"{before.MemoryUsed >> 20} MB before, {closed.MemoryUsed >> 20} MB after closing");
        output.WriteLine($"800 MB taken, {megabytes:0} MB seen, {after.MemoryTotal / 1024 / 1024} MB in this PC");
        Assert.InRange(megabytes, 650, 1000);
    }

    [Fact]
    public void OneBusyCoreIsOneShareOfTheProcessor()
    {
        using var load = new TestProgram("processor", "1");
        Thread.Sleep(2000);
        _meter.ReadPrograms();
        var before = load.Process.TotalProcessorTime;
        var watch = Stopwatch.StartNew();
        Thread.Sleep(4000);
        var measured = Find(load).ProcessorPercent;
        load.Process.Refresh();
        var expected = 100 * (load.Process.TotalProcessorTime - before).TotalSeconds
            / (watch.Elapsed.TotalSeconds * Environment.ProcessorCount);
        output.WriteLine($"Windows counts {expected:0.0} %, ShintView shows {measured:0.0} %");
        Assert.InRange(measured, expected - 2, expected + 2);
        Assert.True(measured > 60d / Environment.ProcessorCount);
    }

    [Fact]
    public void TheDiskAndGraphicsValuesArePossible()
    {
        _meter.ReadSystem(DateTime.Now);
        Thread.Sleep(1100);
        var snapshot = _meter.ReadSystem(DateTime.Now)!;
        var drive = new DriveInfo("C");
        output.WriteLine($"Graphics: {snapshot.GraphicsPercent?.ToString("0.0", null) ?? "not available"}");
        Assert.Equal(drive.TotalSize, snapshot.DiskTotal);
        Assert.InRange(snapshot.DiskUsed, 1, drive.TotalSize);
        Assert.True(snapshot.GraphicsPercent is null or (>= 0 and <= 100));
    }

    [Fact]
    public void ReadingStaysCheap()
    {
        _meter.ReadPrograms();
        var process = Process.GetCurrentProcess();
        var before = process.TotalProcessorTime;
        for (var turn = 0; turn < 20; turn++)
        {
            _meter.ReadSystem(DateTime.Now);
            _meter.ReadPrograms();
        }

        process.Refresh();
        var milliseconds = (process.TotalProcessorTime - before).TotalMilliseconds / 20;
        output.WriteLine($"{milliseconds:0.0} ms of processor per reading, {_meter.ReadPrograms().Count} programs");
        Assert.True(milliseconds < 60);
    }

    public void Dispose() => _meter.Dispose();

    private SystemSnapshot WaitForStableMemory()
    {
        // The processor needs two readings apart: one made right after the start can be empty.
        Thread.Sleep(1100);
        var before = _meter.ReadSystem(DateTime.Now)!;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            Thread.Sleep(2000);
            var now = _meter.ReadSystem(DateTime.Now)!;
            if (Math.Abs(now.MemoryUsed - before.MemoryUsed) < 15 << 20)
            {
                return now;
            }

            before = now;
        }

        throw new InvalidOperationException("The memory of this PC never stops moving.");
    }

    private static long MemoryUsedForWindows()
    {
        Assert.True(GetPerformanceInfo(out var pages, Marshal.SizeOf<MemoryPages>()));
        return (pages.PhysicalTotal - pages.PhysicalAvailable) * pages.PageSize;
    }

    [LibraryImport("psapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetPerformanceInfo(out MemoryPages pages, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryPages
    {
        public int Size;
        public nint CommitTotal;
        public nint CommitLimit;
        public nint CommitPeak;
        public nint PhysicalTotal;
        public nint PhysicalAvailable;
        public nint SystemCache;
        public nint KernelTotal;
        public nint KernelPaged;
        public nint KernelNonpaged;
        public nint PageSize;
        public int HandleCount;
        public int ProcessCount;
        public int ThreadCount;
    }

    private ProgramUsage Find(TestProgram program) =>
        _meter.ReadPrograms().Single(usage => usage.Id.Equals(program.Process.MainModule!.FileName, StringComparison.OrdinalIgnoreCase));
}
