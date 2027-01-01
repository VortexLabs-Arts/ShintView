using ShintView.Core.Programs;

namespace ShintView.Core.Measures;

public enum Measure
{
    Processor,
    Memory,
    Graphics,
    Disk,
}

public sealed record SystemSnapshot(
    DateTime Time,
    double ProcessorPercent,
    long MemoryUsed,
    long MemoryTotal,
    double? GraphicsPercent,
    string DiskName,
    long DiskUsed,
    long DiskTotal,
    double? ReceivedPerSecond = null,
    double? SentPerSecond = null)
{
    public double MemoryPercent => 100.0 * MemoryUsed / MemoryTotal;

    public double DiskPercent => 100.0 * DiskUsed / DiskTotal;

    public double? PercentOf(Measure measure) => measure switch
    {
        Measure.Processor => ProcessorPercent,
        Measure.Memory => MemoryPercent,
        Measure.Graphics => GraphicsPercent,
        _ => DiskPercent,
    };
}

public enum ProgramLock
{
    None,
    Windows,
    ShintView,
    Protected,
}

public sealed record ProcessUsage(string Name, double ProcessorPercent, long MemoryBytes, double DiskBytesPerSecond);

public sealed record ProgramUsage(string Id, string Name, ProgramLock Lock, IReadOnlyList<ProcessUsage> Processes)
{
    public string Name { get; init; } = PlainName.Of(Name);

    public bool IsNamedAfterItsFile { get; init; }

    public double ProcessorPercent => Processes.Sum(process => process.ProcessorPercent);

    public long MemoryBytes => Processes.Sum(process => process.MemoryBytes);

    public double DiskBytesPerSecond => Processes.Sum(process => process.DiskBytesPerSecond);
}
