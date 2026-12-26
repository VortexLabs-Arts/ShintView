namespace ShintView.Core.Measures;

public static class ProgramRanking
{
    private const double BusyDiskBytesPerSecond = 200_000_000;

    public static IReadOnlyList<ProgramUsage> Greediest(IEnumerable<ProgramUsage> programs, long memoryTotal, int count) =>
    [
        .. programs
            .OrderByDescending(program => Greed(program, memoryTotal))
            .ThenBy(program => program.Name, StringComparer.Ordinal)
            .Take(count),
    ];

    public static IReadOnlyList<ProgramUsage> Greediest(IEnumerable<ProgramUsage> programs, Measure measure, int count) =>
    [
        .. programs
            .OrderByDescending(program => measure == Measure.Processor ? program.ProcessorPercent : program.MemoryBytes)
            .ThenBy(program => program.Name, StringComparer.Ordinal)
            .Take(count),
    ];

    private static double Greed(ProgramUsage program, long memoryTotal) => Math.Max(
        Math.Max(program.ProcessorPercent / 100, (double)program.MemoryBytes / memoryTotal),
        program.DiskBytesPerSecond / BusyDiskBytesPerSecond);
}
