using System.Buffers.Binary;
using System.Text;

namespace ShintView.Core.Hardware;

/// <summary>Reads the memory slots in the SMBIOS table that every PC keeps about itself.</summary>
public static class MemoryTable
{
    private const byte Array = 16;
    private const byte Slot = 17;
    private const byte End = 127;
    private const byte ForWindows = 3;
    private const byte SolderedChip = 0x05;
    private const byte SolderedRow = 0x0B;
    private const ushort Unknown = 0xFFFF;
    private const ushort SeeLongSize = 0x7FFF;
    private const ushort InKilobytes = 0x8000;

    public static MemoryPart Read(ReadOnlySpan<byte> table)
    {
        var slots = SlotsIn(table);
        var modules = slots.Where(slot => slot.Size != 0).ToArray();
        var areModules = modules.Length > 0 && !modules.Any(module => module.IsSoldered);
        var (speed, rated) = (Slowest(modules, module => module.Speed), Slowest(modules, module => module.RatedSpeed));
        return new MemoryPart
        {
            Total = Total(modules),
            Kind = Same(modules.Select(module => module.Kind)),
            Speed = RealSpeed(speed, rated),
            RatedSpeed = rated,
            Modules = areModules ? modules.Length : null,
            Slots = areModules ? slots.Count : null,
        };
    }

    /// <summary>The modules one by one. The chips soldered to the board count as one.</summary>
    public static IReadOnlyList<MemoryStick> ReadSticks(ReadOnlySpan<byte> table)
    {
        var modules = SlotsIn(table).ToLookup(slot => slot.IsSoldered);
        var soldered = modules[true].Where(chip => chip.Size != 0).ToArray();
        return
        [
            .. soldered.Length == 0 ? (MemoryStick[])[] :
            [
                new MemoryStick
                {
                    IsSoldered = true,
                    Maker = Same(soldered.Select(chip => chip.Maker)),
                    Reference = Same(soldered.Select(chip => chip.Reference)),
                    Size = Total(soldered),
                    Speed = RealSpeed(Slowest(soldered, chip => chip.Speed), Slowest(soldered, chip => chip.RatedSpeed)),
                },
            ],
            .. modules[false].Where(module => module.Size != 0).Select(module => new MemoryStick
            {
                Place = module.Place,
                Maker = module.Maker,
                Reference = module.Reference,
                Size = module.Size,
                Speed = RealSpeed(module.Speed, module.RatedSpeed),
            }),
        ];
    }

    private static List<Module> SlotsIn(ReadOnlySpan<byte> table)
    {
        var arrays = new List<ushort>();
        var slots = new List<Module>();
        while (table.Length >= 4 && table[1] >= 4 && table[1] <= table.Length && table[0] != End)
        {
            var item = table[..table[1]];
            if (item[0] == Array && item.Length > 5 && item[5] == ForWindows)
            {
                arrays.Add(BinaryPrimitives.ReadUInt16LittleEndian(item[2..]));
            }
            else if (item[0] == Slot && item.Length > 0x12)
            {
                slots.Add(ModuleIn(item, table[item.Length..]));
            }

            table = AfterTexts(table[item.Length..]);
        }

        slots.RemoveAll(slot => !arrays.Contains(slot.Array));
        return slots;
    }

    private static Module ModuleIn(ReadOnlySpan<byte> item, ReadOnlySpan<byte> texts)
    {
        var size = Word(item, 0x0C);
        return new Module(
            BinaryPrimitives.ReadUInt16LittleEndian(item[4..]),
            size switch
            {
                Unknown => null,
                SeeLongSize => item.Length >= 0x20 ? (long)(BinaryPrimitives.ReadUInt32LittleEndian(item[0x1C..]) & int.MaxValue) << 20 : null,
                >= InKilobytes => (long)(size - InKilobytes) << 10,
                _ => (long)size << 20,
            },
            KindOf(item[0x12]),
            SpeedIn(item, 0x20, 0x58),
            SpeedIn(item, 0x15, 0x54),
            item[0x0E] is SolderedChip or SolderedRow || KindOf(item[0x12])?.StartsWith("LP", StringComparison.Ordinal) == true,
            MakerText.Clean(TextAt(item, 0x10, texts)),
            MakerText.CleanMemoryMaker(TextAt(item, 0x17, texts)),
            MakerText.CleanReference(TextAt(item, 0x1A, texts)));
    }

    // A damaged or careless table can point to its serial number in the place of a name: that text is never read.
    private static string? TextAt(ReadOnlySpan<byte> item, int at, ReadOnlySpan<byte> texts)
    {
        const int SerialNumber = 0x18;
        const int Label = 0x19;
        if (item.Length <= Math.Max(at, Label) || item[at] == 0 || item[at] == item[SerialNumber] || item[at] == item[Label])
        {
            return null;
        }

        for (var number = 1; texts is not ([] or [0, ..]); number++)
        {
            var end = texts.IndexOf((byte)0);
            if (end < 0)
            {
                return null;
            }

            if (number == item[at])
            {
                return Encoding.ASCII.GetString(texts[..end]);
            }

            texts = texts[(end + 1)..];
        }

        return null;
    }

    private static int? SpeedIn(ReadOnlySpan<byte> item, int at, int highSpeedAt) => Word(item, at) switch
    {
        0 => null,
        Unknown => item.Length >= highSpeedAt + 4 && BinaryPrimitives.ReadInt32LittleEndian(item[highSpeedAt..]) is > 0 and var speed ? speed : null,
        var speed => speed,
    };

    private static int? Slowest(Module[] modules, Func<Module, int?> speedOf) =>
        modules.Length > 0 && modules.All(module => speedOf(module) is not null) ? modules.Min(speedOf) : null;

    // Some boards give one speed in MHz and the other in MT/s, twice as many: such a "half speed" is not a real one.
    private static bool IsHalf(int? speed, int? rated) => Math.Abs((2.0 * speed / rated ?? 0) - 1) < 0.05;

    private static int? RealSpeed(int? speed, int? rated) => IsHalf(speed, rated) ? null : speed;

    private static long? Total(Module[] modules) =>
        modules.Length > 0 && modules.All(module => module.Size > 0) ? modules.Sum(module => module.Size) : null;

    private static ushort Word(ReadOnlySpan<byte> item, int at) =>
        item.Length >= at + 2 ? BinaryPrimitives.ReadUInt16LittleEndian(item[at..]) : (ushort)0;

    private static ReadOnlySpan<byte> AfterTexts(ReadOnlySpan<byte> table)
    {
        var end = table.IndexOf((ReadOnlySpan<byte>)[0, 0]);
        return end < 0 ? [] : table[(end + 2)..];
    }

    private static string? Same(IEnumerable<string?> kinds) => kinds.Distinct().ToArray() is [var only] ? only : null;

    private static string? KindOf(byte kind) => kind switch
    {
        0x12 => "DDR",
        0x13 or 0x14 => "DDR2",
        0x18 => "DDR3",
        0x1A => "DDR4",
        0x1B => "LPDDR",
        0x1C => "LPDDR2",
        0x1D => "LPDDR3",
        0x1E => "LPDDR4",
        0x22 => "DDR5",
        0x23 => "LPDDR5",
        _ => null,
    };

    private readonly record struct Module(
        ushort Array, long? Size, string? Kind, int? Speed, int? RatedSpeed, bool IsSoldered,
        string? Place, string? Maker, string? Reference);
}
