using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public sealed record ExamplePc(string Name, params PcPart[] Parts)
{
    private const long Gigabyte = 1L << 30;
    private const long DriveGigabyte = 1_000_000_000;

    public static ExamplePc GamingTower { get; } = new(
        "tour-intel-nvidia",
        new ProcessorPart { Name = "Intel Core i7-13700K", Cores = 16, Threads = 24, Gigahertz = 3.4 },
        new BoardPart { Maker = "ASUS", Model = "PRIME Z790-P", BiosVersion = "1661", BiosDate = new DateOnly(2024, 4, 18) },
        new MemoryPart
        {
            Total = 32 * Gigabyte, Kind = "DDR5", Speed = 6000, RatedSpeed = 6000, Modules = 2, Slots = 4,
            Sticks =
            [
                new MemoryStick { Place = "DIMM_A2", Maker = "Corsair", Reference = "CMK32GX5M2B6000C36", Size = 16 * Gigabyte, Speed = 6000 },
                new MemoryStick { Place = "DIMM_B2", Size = 16 * Gigabyte, Speed = 6000 },
            ],
        },
        new GraphicsPart(
        [
            new GraphicsCard { Name = "Intel UHD Graphics 770", IsDedicated = false, DriverVersion = "32.0.101.6078" },
            new GraphicsCard { Name = "NVIDIA GeForce RTX 4070", IsDedicated = true, Memory = 12 * Gigabyte, DriverVersion = "32.0.15.6614", CardMaker = "MSI" },
        ]),
        new DrivesPart(
        [
            new PhysicalDrive { Name = "Samsung SSD 990 PRO", HoldsWindows = true, Kind = DriveKind.NvmeSsd, Size = 1000 * DriveGigabyte, Health = DriveHealth.Good },
            new PhysicalDrive { Name = "Seagate BarraCuda", Kind = DriveKind.HardDisk, Size = 4000 * DriveGigabyte, Health = DriveHealth.Good },
        ]),
        new ScreensPart(
        [
            new PcScreen { Name = "LG ULTRAGEAR", Width = 2560, Height = 1440, Hertz = 165, BestHertz = 165 },
            new PcScreen { Name = "DELL U2419H", Width = 1920, Height = 1080, Hertz = 60, BestHertz = 75 },
        ]),
        new BatteryPart { IsPresent = false },
        new WindowsPart { Edition = "Windows 11 Home", EditionId = "Core", Version = "24H2", Build = "26100.2605" },
        new DevicesPart([]),
        new CablePart { IsPlugged = true, BitsPerSecond = 1_000_000_000 },
        new RestartPart(TimeSpan.FromHours(9)),
        new UpdatePart(WaitsForRestart: false),
        new PowerPart { IsPluggedIn = true, SavesEnergy = false },
        new ProtectionPart { HasAntivirus = true, Antivirus = "Microsoft Defender Antivirus", HasFirewall = true },
        new InstalledUpdatesPart(new DateOnly(2026, 3, 11)),
        new WaitingUpdatesPart(0, new DateOnly(2026, 3, 14)),
        new SecurityPart { StartsSafely = true, Chip = SecurityChip.Current, IsEncrypted = true, AsksBeforeChanges = true, ProtectsMemory = true, AcceptsRemoteDesktop = false });

    public static ExamplePc Laptop { get; } = new(
        "portable-amd",
        new ProcessorPart { Name = "AMD Ryzen 7 7840U", Cores = 8, Threads = 16, Gigahertz = 3.3 },
        new BoardPart { Maker = "LENOVO", Model = "21K3", BiosVersion = "R2FET40W", BiosDate = new DateOnly(2024, 1, 9) },
        new MemoryPart
        {
            Total = 16 * Gigabyte, Kind = "LPDDR5", Speed = 6400, RatedSpeed = 6400,
            Sticks = [new MemoryStick { IsSoldered = true, Maker = "Samsung", Size = 16 * Gigabyte, Speed = 6400 }],
        },
        new GraphicsPart([new GraphicsCard { Name = "AMD Radeon 780M", IsDedicated = false, DriverVersion = "31.0.24002.92" }]),
        new DrivesPart([new PhysicalDrive { Name = "WD PC SN740", HoldsWindows = true, Kind = DriveKind.NvmeSsd, Size = 512 * DriveGigabyte, Health = DriveHealth.Good }]),
        new ScreensPart([new PcScreen { Width = 1920, Height = 1200, Hertz = 60, BestHertz = 60 }]),
        new BatteryPart { DesignedCapacity = 52_500, FullCapacity = 44_100 },
        new WindowsPart { Edition = "Windows 11 Pro", EditionId = "Professional", Version = "25H2", Build = "26200.7462" },
        new DevicesPart([new FaultyDevice(DeviceFault.NoDriver, "Fingerprint sensor")]),
        new CablePart(),
        new RestartPart(TimeSpan.FromDays(12)),
        new UpdatePart(WaitsForRestart: true),
        new PowerPart { IsPluggedIn = true, SavesEnergy = true },
        new ProtectionPart { HasAntivirus = true, Antivirus = "Microsoft Defender Antivirus", HasFirewall = true },
        new InstalledUpdatesPart(new DateOnly(2026, 2, 12)),
        new WaitingUpdatesPart(2, new DateOnly(2026, 3, 13)),
        new SecurityPart { StartsSafely = true, Chip = SecurityChip.Current, IsEncrypted = false, AsksBeforeChanges = true, ProtectsMemory = false, AcceptsRemoteDesktop = false });

    public static ExamplePc OldTower { get; } = new(
        "vieux-pc-peu-bavard",
        new ProcessorPart { Name = "AMD FX-6300", Cores = 6, Threads = 6, Gigahertz = 3.5 },
        new BoardPart { Maker = MakerText.Clean("To be filled by O.E.M."), Model = MakerText.Clean("Default string"), BiosVersion = "P1.40" },
        new MemoryPart { Total = 8 * Gigabyte, Modules = 1 },
        new GraphicsPart([new GraphicsCard { Name = "AMD Radeon RX 560", IsDedicated = true }]),
        new DrivesPart([new PhysicalDrive { HoldsWindows = true, Kind = DriveKind.HardDisk, Size = 1000 * DriveGigabyte, Health = DriveHealth.Errors }]),
        new BatteryPart { IsPresent = false },
        new WindowsPart { Edition = "Windows 10 Home", EditionId = "Core", Version = "22H2", Build = "19045.5247" },
        new DevicesPart([]),
        new CablePart { IsPlugged = true, BitsPerSecond = 100_000_000 },
        new RestartPart(TimeSpan.FromDays(1)),
        new InstalledUpdatesPart(new DateOnly(2025, 10, 15)),
        new SecurityPart { StartsSafely = false, Chip = SecurityChip.Missing, AsksBeforeChanges = true, AcceptsRemoteDesktop = false });
}

public sealed class SampleHardware : IHardware
{
    public ExamplePc Pc { get; set; } = ExamplePc.GamingTower;

    public TimeSpan Pace { get; init; }

    public HashSet<PartKind> Broken { get; } = [];

    public HashSet<PartKind> Slow { get; } = [];

    public HashSet<PartKind> Queued { get; } = [];

    public List<PartKind> Asked { get; } = [];

    public async Task<PcPart?> ReadAsync(PartKind kind, IProgress<PartKind>? started = null)
    {
        Asked.Add(kind);
        if (!Queued.Contains(kind))
        {
            started?.Report(kind);
        }

        if (Slow.Contains(kind))
        {
            await new TaskCompletionSource().Task;
        }

        if (Pace > TimeSpan.Zero)
        {
            await Task.Delay(Pace * ((int)kind + 1));
        }

        return Broken.Contains(kind)
            ? throw new InvalidOperationException($"{kind} does not answer")
            : Pc.Parts.SingleOrDefault(part => part.GetType().Name == $"{kind}Part");
    }
}
