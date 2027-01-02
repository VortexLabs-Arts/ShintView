using System.Buffers.Binary;
using System.Text;

namespace ShintView.Tests.Samples;

/// <summary>Invented memory tables, in the format that PCs use.</summary>
public static class SampleMemoryTable
{
    public static byte[] Of(params byte[][] items) => [.. items.SelectMany(item => item), 127, 4, 0, 1, 0, 0];

    public static byte[] Bank(ushort number, byte use = 3)
    {
        var item = Item(16, 0x17, number);
        item[5] = use;
        return [.. item, 0, 0];
    }

    public static byte[] Module(ushort bank, ushort size, byte kind, ushort speed, int longSize = 0, ushort realSpeed = 0, byte shape = 9) =>
        Named(bank, size, kind, speed, null, null, longSize, realSpeed, shape);

    /// <summary>A module with its texts: the place, the maker, the serial number and the reference, in the usual order.</summary>
    public static byte[] Named(
        ushort bank, ushort size, byte kind, ushort speed, string? maker, string? reference, int longSize = 0, ushort realSpeed = 0, byte shape = 9)
    {
        var item = Item(17, 0x5C, 100);
        Write(item, 0x04, bank);
        Write(item, 0x0C, size);
        item[0x0E] = shape;
        item[0x12] = kind;
        Write(item, 0x15, speed);
        BinaryPrimitives.WriteInt32LittleEndian(item.AsSpan(0x1C), longSize);
        Write(item, 0x20, realSpeed);
        if (maker is not null && reference is not null)
        {
            (item[0x10], item[0x17], item[0x18], item[0x1A]) = (1, 2, 3, 4);
        }

        return [.. item, .. Encoding.ASCII.GetBytes($"DIMM A1\0{maker ?? "Sample Maker"}\0SERIAL-12345\0{reference ?? "REF-1"}\0"), 0];
    }

    public static byte[] Empty(ushort bank) => Module(bank, 0, 2, 0);

    private static byte[] Item(byte kind, byte length, ushort number)
    {
        var item = new byte[length];
        (item[0], item[1]) = (kind, length);
        Write(item, 2, number);
        return item;
    }

    private static void Write(byte[] item, int at, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(item.AsSpan(at), value);
}
