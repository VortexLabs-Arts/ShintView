using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace ShintView.Core.Disk.Ntfs;

public sealed class MasterFileTable
{
    private const int RootRecord = 5;
    private const int BadClustersRecord = 8;
    private const int ReportEvery = 1 << 15;
    private const byte DosName = 2;
    private const ushort IsUsed = 1;
    private const ushort IsFolder = 2;
    private const uint IsNameOfAnotherPlace = 0x2000_0000;
    private const uint CloudFamily = 0x9000_001A;
    private const uint CloudFamilyMask = 0xFFFF_0FFF;

    private readonly NtfsVolume _volume;
    private readonly Entry[] _entries;
    private readonly List<Link> _links = [];
    private readonly List<char> _names = [];

    private MasterFileTable(Stream volume)
    {
        _volume = new NtfsVolume(volume);
        _entries = _volume.RecordCount > RootRecord
            ? new Entry[_volume.RecordCount]
            : throw new InvalidDataException("The master file table is damaged.");
    }

    public static void Copy(Stream volume, ScanStreamWriter target, CancellationToken cancellation)
    {
        var table = new MasterFileTable(volume);
        table.Read(target, cancellation);
        table.Write(target);
        target.Finish();
    }

    private void Read(ScanStreamWriter target, CancellationToken cancellation)
    {
        var files = 0;
        foreach (var (index, record) in _volume.Records())
        {
            var header = record.AsSpan();
            var state = BinaryPrimitives.ReadUInt16LittleEndian(header[0x16..]);
            if ((state & IsUsed) != 0)
            {
                Read(index, record, header, state);
                files++;
            }

            if (index % ReportEvery == 0)
            {
                cancellation.ThrowIfCancellationRequested();
                target.Progress(files, 95.0 * index / _entries.Length);
            }
        }
    }

    private void Read(int index, ArraySegment<byte> record, ReadOnlySpan<byte> header, ushort state)
    {
        // A file with many pieces continues in other records, which name their first one.
        var first = BinaryPrimitives.ReadUInt64LittleEndian(header[0x20..]);
        var owner = first == 0 ? index : (int)first;
        if ((uint)owner >= (uint)_entries.Length)
        {
            return;
        }

        ref var entry = ref _entries[owner];
        if (first == 0)
        {
            entry.Sequence = BinaryPrimitives.ReadUInt16LittleEndian(header[0x10..]);
            entry.IsUsed = true;
            if ((state & IsFolder) != 0)
            {
                entry.Kinds |= NodeKinds.Folder;
            }
        }

        foreach (var attribute in NtfsVolume.Attributes(record))
        {
            Read(owner, ref entry, attribute);
        }
    }

    private void Read(int owner, ref Entry entry, ReadOnlySpan<byte> attribute)
    {
        var value = NtfsVolume.ValueOf(attribute);
        switch (BinaryPrimitives.ReadUInt32LittleEndian(attribute))
        {
            case NtfsAttribute.Information when value.Length >= 0x24:
                entry.Modified = BinaryPrimitives.ReadInt64LittleEndian(value[8..]);
                entry.Attributes = (FileAttributes)BinaryPrimitives.ReadUInt32LittleEndian(value[0x20..]);
                break;
            case NtfsAttribute.Name when value.Length >= 0x42 && value[0x41] != DosName && value.Length >= 0x42 + (value[0x40] * 2):
                var parent = BinaryPrimitives.ReadUInt64LittleEndian(value);
                _links.Add(new Link(owner, (uint)parent, (ushort)(parent >> 48), _names.Count, value[0x40]));
                _names.AddRange(MemoryMarshal.Cast<byte, char>(value.Slice(0x42, value[0x40] * 2)));
                entry.Names++;
                break;
            case NtfsAttribute.Data when owner != BadClustersRecord || attribute[9] == 0:
                entry.Size += PlaceTaken(attribute, value);
                break;
            case NtfsAttribute.ReparsePoint when value.Length >= 4:
                entry.Tag = BinaryPrimitives.ReadUInt32LittleEndian(value);
                break;
        }
    }

    private static long PlaceTaken(ReadOnlySpan<byte> attribute, ReadOnlySpan<byte> value)
    {
        const ushort compressedOrSparse = 0x80FF;
        if (attribute[8] == 0)
        {
            return (value.Length + 7L) / 8 * 8;
        }

        var isFirstPiece = BinaryPrimitives.ReadInt64LittleEndian(attribute[0x10..]) == 0;
        if (!isFirstPiece || attribute.Length < 0x40)
        {
            return 0;
        }

        var isSmaller = (BinaryPrimitives.ReadUInt16LittleEndian(attribute[0x0C..]) & compressedOrSparse) != 0;
        return Math.Max(0, BinaryPrimitives.ReadInt64LittleEndian(attribute[(isSmaller && attribute.Length >= 0x48 ? 0x40 : 0x28)..]));
    }

    private void Write(ScanStreamWriter target)
    {
        var (starts, children) = ByFolder();
        var names = CollectionsMarshal.AsSpan(_names);
        var written = new bool[_entries.Length];
        var waiting = new Queue<(int Record, int Node)>([(RootRecord, DiskTree.Root)]);
        written[RootRecord] = true;
        while (waiting.TryDequeue(out var folder))
        {
            for (var position = starts[folder.Record]; position < starts[folder.Record + 1]; position++)
            {
                var link = _links[children[position]];
                ref var entry = ref _entries[link.Record];
                var isFolder = (entry.Kinds & NodeKinds.Folder) != 0;
                if (isFolder && written[link.Record])
                {
                    continue;
                }

                written[link.Record] = true;
                var kinds = KindsOf(entry);
                var isElsewhere = (kinds & NodeKinds.Link) != 0;
                var node = target.Add(
                    folder.Node,
                    names.Slice(link.Name, link.NameLength),
                    isFolder || isElsewhere ? 0 : entry.Size,
                    entry.Modified,
                    kinds,
                    sharedId: !isFolder && !isElsewhere && entry.Names > 1 ? link.Record : 0);
                if (isFolder && !isElsewhere)
                {
                    waiting.Enqueue((link.Record, node));
                }
            }
        }
    }

    private static NodeKinds KindsOf(in Entry entry)
    {
        var kinds = entry.Kinds;
        if ((entry.Tag & IsNameOfAnotherPlace) != 0)
        {
            kinds |= NodeKinds.Link;
        }

        var isInCloud = (entry.Tag & CloudFamilyMask) == CloudFamily && entry.Size == 0;
        if (isInCloud || OnlineFiles.IsOnlineOnly(entry.Attributes))
        {
            kinds |= NodeKinds.OnlineOnly;
        }

        return kinds;
    }

    private (int[] Starts, int[] Children) ByFolder()
    {
        var starts = new int[_entries.Length + 1];
        foreach (var link in _links)
        {
            if (IsPlaced(link))
            {
                starts[link.Parent + 1]++;
            }
        }

        for (var index = 1; index < starts.Length; index++)
        {
            starts[index] += starts[index - 1];
        }

        var next = (int[])starts.Clone();
        var children = new int[starts[^1]];
        for (var index = 0; index < _links.Count; index++)
        {
            if (IsPlaced(_links[index]))
            {
                children[next[_links[index].Parent]++] = index;
            }
        }

        return (starts, children);
    }

    private bool IsPlaced(Link link) => link.Parent < _entries.Length
        && link.Record != RootRecord
        && _entries[link.Record].IsUsed
        && _entries[link.Parent] is { IsUsed: true } parent
        && parent.Sequence == link.ParentSequence
        && (parent.Kinds & NodeKinds.Folder) != 0;

    private readonly record struct Link(int Record, uint Parent, ushort ParentSequence, int Name, byte NameLength);

    private struct Entry
    {
        public long Size;
        public long Modified;
        public FileAttributes Attributes;
        public uint Tag;
        public ushort Sequence;
        public ushort Names;
        public NodeKinds Kinds;
        public bool IsUsed;
    }
}
