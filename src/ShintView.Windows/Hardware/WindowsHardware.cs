using System.Globalization;
using System.Management;
using System.Numerics;
using Microsoft.Win32;
using ShintView.Core.Hardware;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.System.SystemInformation;

namespace ShintView.Windows.Hardware;

public sealed class WindowsHardware : IHardware
{
    private const string Description = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\";
    private const string WindowsKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const int FirstWindows11 = 22000;

    public Task<PcPart?> ReadAsync(PartKind kind) => Task.Run<PcPart?>(() => kind switch
    {
        PartKind.Processor => ReadProcessor(),
        PartKind.Board => ReadBoard(),
        PartKind.Memory => ReadMemory(),
        PartKind.Graphics => new GraphicsPart(GraphicsCards.Read()),
        PartKind.Drives => ReadDrives(),
        PartKind.Screens => new ScreensPart(Screens.Read()),
        PartKind.Battery => Batteries.Read(),
        _ => ReadWindows(),
    });

    private static ProcessorPart ReadProcessor()
    {
        const string Key = Description + @"CentralProcessor\0";
        var (cores, threads) = CountCores();
        return new ProcessorPart
        {
            Name = MakerText.CleanModel(Text(Key, "ProcessorNameString")),
            Cores = cores,
            Threads = threads,
            Gigahertz = Registry.GetValue(Key, "~MHz", null) is int and > 0 and var megahertz ? megahertz / 1000.0 : null,
        };
    }

    private static unsafe (int? Cores, int? Threads) CountCores()
    {
        uint size = 0;
        PInvoke.GetLogicalProcessorInformationEx(LOGICAL_PROCESSOR_RELATIONSHIP.RelationProcessorCore, null, &size);
        if (size == 0)
        {
            return (null, null);
        }

        var (cores, threads) = (0, 0);
        fixed (byte* start = new byte[size])
        {
            if (!PInvoke.GetLogicalProcessorInformationEx(
                LOGICAL_PROCESSOR_RELATIONSHIP.RelationProcessorCore, (SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX*)start, &size))
            {
                return (null, null);
            }

            for (var at = start; at < start + size; at += ((SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX*)at)->Size)
            {
                ref var core = ref ((SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX*)at)->Anonymous.Processor;
                cores++;
                foreach (ref readonly var group in core.GroupMask.AsSpan(core.GroupCount))
                {
                    threads += BitOperations.PopCount((ulong)group.Mask);
                }
            }
        }

        return (cores, threads);
    }

    private static BoardPart ReadBoard()
    {
        const string Key = Description + "BIOS";
        return new BoardPart
        {
            Maker = MakerText.Clean(Text(Key, "BaseBoardManufacturer")),
            Model = MakerText.Clean(Text(Key, "BaseBoardProduct")),
            BiosVersion = MakerText.Clean(Text(Key, "BIOSVersion")),
            BiosDate = DateOnly.TryParseExact(Text(Key, "BIOSReleaseDate"), "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date
                : null,
        };
    }

    private static MemoryPart ReadMemory()
    {
        const int Header = 8;
        const FIRMWARE_TABLE_PROVIDER Smbios = (FIRMWARE_TABLE_PROVIDER)0x52534D42;
        var table = new byte[PInvoke.GetSystemFirmwareTable(Smbios, 0, null)];
        PInvoke.GetSystemFirmwareTable(Smbios, 0, table);
        var memory = table.Length > Header ? MemoryTable.Read(table.AsSpan(Header)) : new MemoryPart();
        return PInvoke.GetPhysicallyInstalledSystemMemory(out var kilobytes) ? memory with { Total = (long)kilobytes << 10 } : memory;
    }

    private static DrivesPart ReadDrives()
    {
        const int Usb = 7;
        const int FileOpenedAsADrive = 15;
        const int Nvme = 17;
        const int HardDisk = 3;
        const int Ssd = 4;
        using var search = new ManagementObjectSearcher(
            @"root\Microsoft\Windows\Storage",
            "SELECT DeviceId, FriendlyName, MediaType, BusType, Size, HealthStatus FROM MSFT_PhysicalDisk");
        using var found = search.Get();
        var drives = new List<(int Number, PhysicalDrive Drive)>();
        foreach (var disk in found)
        {
            using (disk)
            {
                var size = Convert.ToInt64(disk["Size"], CultureInfo.InvariantCulture);
                if (size == 0 || Number(disk["BusType"]) == FileOpenedAsADrive)
                {
                    continue;
                }

                drives.Add((
                    int.TryParse(disk["DeviceId"] as string, CultureInfo.InvariantCulture, out var number) ? number : int.MaxValue,
                    new PhysicalDrive
                    {
                        Name = MakerText.Clean(disk["FriendlyName"] as string),
                        Size = size,
                        Kind = (Number(disk["BusType"]), Number(disk["MediaType"])) switch
                        {
                            (Usb, _) => DriveKind.Usb,
                            (Nvme, _) => DriveKind.NvmeSsd,
                            (_, HardDisk) => DriveKind.HardDisk,
                            (_, Ssd) => DriveKind.Ssd,
                            _ => DriveKind.Unknown,
                        },
                        IsHealthy = Number(disk["HealthStatus"]) switch
                        {
                            0 => true,
                            1 or 2 => false,
                            _ => null,
                        },
                    }));
            }
        }

        return new DrivesPart([.. drives.OrderBy(drive => drive.Number).Select(drive => drive.Drive)]);

        static int? Number(object? value) => value is null ? null : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    private static WindowsPart ReadWindows()
    {
        var name = Text(WindowsKey, "ProductName");
        var build = Text(WindowsKey, "CurrentBuild");
        // The name in the registry still says "Windows 10" on Windows 11.
        if (int.TryParse(build, CultureInfo.InvariantCulture, out var number) && number >= FirstWindows11)
        {
            name = name?.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
        }

        return new WindowsPart
        {
            Edition = MakerText.Clean(name),
            Version = MakerText.Clean(Text(WindowsKey, "DisplayVersion") ?? Text(WindowsKey, "ReleaseId")),
            Build = build is null ? null : Registry.GetValue(WindowsKey, "UBR", null) is int revision ? $"{build}.{revision}" : build,
        };
    }

    private static string? Text(string key, string name) => Registry.GetValue(key, name, null) as string;
}
