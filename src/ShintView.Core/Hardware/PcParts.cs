namespace ShintView.Core.Hardware;

public enum PartKind
{
    Processor,
    Board,
    Memory,
    Graphics,
    Drives,
    Screens,
    Battery,
    Windows,
}

public enum DriveKind
{
    Unknown,
    HardDisk,
    Ssd,
    NvmeSsd,
    Usb,
}

public abstract record PcPart;

public sealed record ProcessorPart : PcPart
{
    public string? Name { get; init; }

    public int? Cores { get; init; }

    public int? Threads { get; init; }

    public double? Gigahertz { get; init; }
}

public sealed record BoardPart : PcPart
{
    public string? Maker { get; init; }

    public string? Model { get; init; }

    public string? BiosVersion { get; init; }

    public DateOnly? BiosDate { get; init; }
}

public sealed record MemoryPart : PcPart
{
    public long? Total { get; init; }

    public string? Kind { get; init; }

    public int? Speed { get; init; }

    public int? Modules { get; init; }

    public int? Slots { get; init; }
}

public sealed record GraphicsCard
{
    public string? Name { get; init; }

    public bool? IsDedicated { get; init; }

    public long? Memory { get; init; }

    public string? DriverVersion { get; init; }
}

public sealed record GraphicsPart(IReadOnlyList<GraphicsCard> Cards) : PcPart;

public sealed record PhysicalDrive
{
    public string? Name { get; init; }

    public DriveKind Kind { get; init; }

    public long? Size { get; init; }

    public DriveHealth Health { get; init; }
}

public sealed record DrivesPart(IReadOnlyList<PhysicalDrive> Drives) : PcPart;

public sealed record PcScreen
{
    public string? Name { get; init; }

    public int? Width { get; init; }

    public int? Height { get; init; }

    public double? Hertz { get; init; }
}

public sealed record ScreensPart(IReadOnlyList<PcScreen> Screens) : PcPart;

public readonly record struct BatteryReading(bool IsOfThePc, long? DesignedCapacity, long? FullCapacity);

public sealed record BatteryPart : PcPart
{
    /// <summary>Adds up the batteries of the PC. A battery that does not answer is null, and hides the total.</summary>
    public static BatteryPart From(IReadOnlyCollection<BatteryReading?> batteries)
    {
        if (batteries.Count > 0 && batteries.All(battery => battery is { IsOfThePc: false }))
        {
            return new BatteryPart { IsPresent = false };
        }

        var own = batteries.Where(battery => battery is not { IsOfThePc: false }).ToArray();
        return new BatteryPart
        {
            DesignedCapacity = Total(own.Select(battery => battery?.DesignedCapacity)),
            FullCapacity = Total(own.Select(battery => battery?.FullCapacity)),
        };
    }

    public bool IsPresent { get; init; } = true;

    public long? DesignedCapacity { get; init; }

    public long? FullCapacity { get; init; }

    public double? KeptPercent => DesignedCapacity is > 0 and { } designed && FullCapacity is > 0 and { } full
        ? Math.Min(100, 100.0 * full / designed)
        : null;

    private static long? Total(IEnumerable<long?> capacities) =>
        capacities.Any() && capacities.All(capacity => capacity > 0) ? capacities.Sum() : null;
}

public sealed record WindowsPart : PcPart
{
    public string? Edition { get; init; }

    public string? Version { get; init; }

    public string? Build { get; init; }
}
