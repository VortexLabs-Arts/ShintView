using System.Buffers.Binary;

namespace ShintView.Core.Disk.Ntfs;

internal readonly record struct Extent(long FirstCluster, long Cluster, long Length);

// The records of the master file table, read straight from the volume in big aligned blocks.
internal sealed class NtfsVolume
{
    private const int BlockLength = 4 << 20;
    private const int LargestSector = 4096;
    private const uint FileSignature = 0x454C4946;

    private readonly Stream _volume;
    private readonly int _sectorLength;
    private readonly int _clusterLength;
    private readonly long _length;
    private readonly List<Extent> _extents = [];

    public NtfsVolume(Stream volume)
    {
        _volume = volume;
        var boot = new byte[LargestSector];
        _volume.Position = 0;
        _volume.ReadExactly(boot);
        _sectorLength = BinaryPrimitives.ReadUInt16LittleEndian(boot.AsSpan(0x0B));
        var sectors = boot[0x0D] <= 0x80 ? boot[0x0D] : 1 << Math.Min(256 - boot[0x0D], 20);
        _clusterLength = _sectorLength * sectors;
        var perRecord = (sbyte)boot[0x40];
        RecordLength = perRecord > 0 ? perRecord * _clusterLength : 1 << Math.Min(-perRecord, 30);
        if (!boot.AsSpan(3, 8).SequenceEqual("NTFS    "u8)
            || _sectorLength is not (512 or 1024 or 2048 or 4096)
            || _clusterLength is <= 0 or > (2 << 20)
            || RecordLength is < 1024 or > (64 << 10))
        {
            throw new InvalidDataException("This is not an NTFS volume.");
        }

        _length = BinaryPrimitives.ReadInt64LittleEndian(boot.AsSpan(0x28)) is > 0 and < long.MaxValue / LargestSector and var count
            ? count * _sectorLength
            : throw new InvalidDataException("This is not an NTFS volume.");
        ReadTableExtents(BinaryPrimitives.ReadInt64LittleEndian(boot.AsSpan(0x30)));
    }

    public int RecordLength { get; }

    public int RecordCount { get; private set; }

    public IEnumerable<(int Index, ArraySegment<byte> Record)> Records()
    {
        var perBlock = BlockLength / RecordLength;
        var block = new byte[BlockLength];
        for (var first = 0; first < RecordCount; first += perBlock)
        {
            var count = Math.Min(perBlock, RecordCount - first);
            ReadTable((long)first * RecordLength, block.AsSpan(0, count * RecordLength));
            for (var index = 0; index < count; index++)
            {
                var record = new ArraySegment<byte>(block, index * RecordLength, RecordLength);
                if (Repair(record))
                {
                    yield return (first + index, record);
                }
            }
        }
    }

    public static IEnumerable<ArraySegment<byte>> Attributes(ArraySegment<byte> record)
    {
        var used = Math.Min((int)BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(0x18)), record.Count);
        for (int position = BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(0x14)); position + 0x18 <= used;)
        {
            var type = BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(position));
            var length = BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(position + 4));
            if (type == uint.MaxValue || length < 0x18 || length > used - position)
            {
                yield break;
            }

            yield return record.Slice(position, (int)length);
            position += (int)length;
        }
    }

    public static ReadOnlySpan<byte> ValueOf(ReadOnlySpan<byte> attribute)
    {
        if (attribute[8] != 0)
        {
            return [];
        }

        var start = BinaryPrimitives.ReadUInt16LittleEndian(attribute[0x14..]);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(attribute[0x10..]);
        return start <= attribute.Length && length <= attribute.Length - start ? attribute.Slice(start, (int)length) : [];
    }

    private static List<Extent> ExtentsOf(ReadOnlySpan<byte> attribute)
    {
        var extents = new List<Extent>();
        var position = (int)BinaryPrimitives.ReadUInt16LittleEndian(attribute[0x20..]);
        var next = BinaryPrimitives.ReadInt64LittleEndian(attribute[0x10..]);
        long cluster = 0;
        while (position < attribute.Length && attribute[position] != 0)
        {
            var lengthBytes = attribute[position] & 0x0F;
            var clusterBytes = attribute[position] >> 4;
            position++;
            if (lengthBytes is 0 or > 7 || clusterBytes > 7 || position + lengthBytes + clusterBytes > attribute.Length)
            {
                throw new InvalidDataException("The list of clusters is damaged.");
            }

            var length = Number(attribute.Slice(position, lengthBytes));
            position += lengthBytes;
            if (length <= 0)
            {
                throw new InvalidDataException("The list of clusters is damaged.");
            }

            if (clusterBytes > 0)
            {
                cluster += Number(attribute.Slice(position, clusterBytes));
                extents.Add(new Extent(next, cluster, length));
            }

            position += clusterBytes;
            next += length;
        }

        return extents;
    }

    private static long Number(ReadOnlySpan<byte> bytes)
    {
        long value = (sbyte)bytes[^1];
        for (var index = bytes.Length - 2; index >= 0; index--)
        {
            value = (value << 8) | bytes[index];
        }

        return value;
    }

    private void ReadTableExtents(long tableCluster)
    {
        var first = new byte[RecordLength];
        ReadAt(tableCluster * _clusterLength, first);
        if (!Repair(first))
        {
            throw new InvalidDataException("The master file table is damaged.");
        }

        byte[] list = [];
        foreach (var attribute in Attributes(first))
        {
            switch (BinaryPrimitives.ReadUInt32LittleEndian(attribute))
            {
                case NtfsAttribute.Data when attribute[8] != 0 && attribute[9] == 0:
                    _extents.AddRange(ExtentsOf(attribute));
                    RecordCount = CountIn(BinaryPrimitives.ReadInt64LittleEndian(attribute.AsSpan(0x30)));
                    break;
                case NtfsAttribute.List:
                    list = ReadList(attribute);
                    break;
            }
        }

        // A very fragmented table describes the rest of itself in other records of the same table.
        foreach (var record in OthersIn(list))
        {
            var other = new byte[RecordLength];
            ReadTable((long)record * RecordLength, other);
            if (!Repair(other))
            {
                throw new InvalidDataException("The master file table is damaged.");
            }

            foreach (var attribute in Attributes(other))
            {
                if (BinaryPrimitives.ReadUInt32LittleEndian(attribute) == NtfsAttribute.Data && attribute[8] != 0 && attribute[9] == 0)
                {
                    _extents.AddRange(ExtentsOf(attribute));
                }
            }
        }
    }

    private int CountIn(long length) => length >= 0 && length <= _length && length / RecordLength <= Array.MaxLength
        ? (int)(length / RecordLength)
        : throw new InvalidDataException("The master file table is damaged.");

    private byte[] ReadList(ArraySegment<byte> attribute)
    {
        if (attribute[8] == 0)
        {
            return ValueOf(attribute).ToArray();
        }

        var length = BinaryPrimitives.ReadInt64LittleEndian(attribute.AsSpan(0x30));
        if (length is < 0 or > (1 << 20))
        {
            throw new InvalidDataException("The master file table is damaged.");
        }

        var whole = new byte[(length + _clusterLength - 1) / _clusterLength * _clusterLength];
        foreach (var extent in ExtentsOf(attribute))
        {
            var start = extent.FirstCluster * _clusterLength;
            if (start >= 0 && start < whole.Length)
            {
                ReadAt(extent.Cluster * _clusterLength, whole.AsSpan((int)start, (int)Math.Min(extent.Length * _clusterLength, whole.Length - start)));
            }
        }

        return whole[..(int)length];
    }

    private static List<int> OthersIn(byte[] list)
    {
        var parts = new List<(long FirstCluster, int Record)>();
        for (var position = 0; position + 0x1A <= list.Length;)
        {
            var entry = list.AsSpan(position);
            var length = BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]);
            if (length < 0x1A)
            {
                break;
            }

            var record = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[0x10..]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(entry) == NtfsAttribute.Data && record != 0)
            {
                parts.Add((BinaryPrimitives.ReadInt64LittleEndian(entry[8..]), record));
            }

            position += length;
        }

        return [.. parts.OrderBy(part => part.FirstCluster).Select(part => part.Record).Distinct()];
    }

    private void ReadTable(long position, Span<byte> target)
    {
        while (target.Length > 0)
        {
            var cluster = position / _clusterLength;
            var extent = _extents.Find(extent => cluster >= extent.FirstCluster && cluster < extent.FirstCluster + extent.Length);
            if (extent.Length == 0)
            {
                throw new InvalidDataException("A part of the master file table is missing.");
            }

            var inside = position - (extent.FirstCluster * _clusterLength);
            var length = (int)Math.Min(target.Length, (extent.Length * _clusterLength) - inside);
            ReadAt((extent.Cluster * _clusterLength) + inside, target[..length]);
            target = target[length..];
            position += length;
        }
    }

    // Windows only accepts whole sectors when it reads a volume.
    private void ReadAt(long position, Span<byte> target)
    {
        if (position < 0 || position > _length + LargestSector)
        {
            throw new InvalidDataException("The volume points outside of itself.");
        }

        var alignment = Math.Max(_sectorLength, LargestSector);
        var start = position / alignment * alignment;
        if (start == position && target.Length % alignment == 0)
        {
            _volume.Position = position;
            _volume.ReadExactly(target);
            return;
        }

        var whole = new byte[(position + target.Length - start + alignment - 1) / alignment * alignment];
        _volume.Position = start;
        _volume.ReadExactly(whole);
        whole.AsSpan((int)(position - start), target.Length).CopyTo(target);
    }

    // The last two bytes of every sector are kept elsewhere in the record and must be put back.
    private static bool Repair(ArraySegment<byte> record)
    {
        const int stride = 512;
        var bytes = record.AsSpan();
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes) != FileSignature)
        {
            return false;
        }

        var start = BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]);
        if (count != (bytes.Length / stride) + 1 || start + (count * 2) > stride)
        {
            return false;
        }

        var mark = bytes.Slice(start, 2);
        for (var index = 1; index < count; index++)
        {
            var end = bytes.Slice((index * stride) - 2, 2);
            if (!end.SequenceEqual(mark))
            {
                return false;
            }

            bytes.Slice(start + (index * 2), 2).CopyTo(end);
        }

        return true;
    }
}

internal static class NtfsAttribute
{
    public const uint Information = 0x10;
    public const uint List = 0x20;
    public const uint Name = 0x30;
    public const uint Data = 0x80;
    public const uint ReparsePoint = 0xC0;
}
