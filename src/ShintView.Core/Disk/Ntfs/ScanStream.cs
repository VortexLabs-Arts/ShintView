using System.Runtime.InteropServices;
using ShintView.Core.Services;

namespace ShintView.Core.Disk.Ntfs;

public sealed class ScanStreamWriter(Stream stream) : IDisposable
{
    private readonly BinaryWriter _writer = new(new BufferedStream(stream, 1 << 16));
    private int _count = 1;

    public void Progress(int files, double percent)
    {
        _writer.Write((byte)ScanMessage.Progress);
        _writer.Write(files);
        _writer.Write(percent);
        _writer.Flush();
    }

    public int Add(int parent, ReadOnlySpan<char> name, long size, long modified, NodeKinds kinds, long sharedId)
    {
        _writer.Write((byte)ScanMessage.Node);
        _writer.Write(parent);
        _writer.Write((byte)kinds);
        _writer.Write(size);
        _writer.Write(modified);
        _writer.Write(sharedId);
        _writer.Write((ushort)name.Length);
        _writer.Write(MemoryMarshal.AsBytes(name));
        return _count++;
    }

    public void Finish()
    {
        _writer.Write((byte)ScanMessage.End);
        _writer.Write(_count);
        _writer.Flush();
    }

    public void Dispose() => _writer.Dispose();
}

public static class ScanStreamReader
{
    private const int LongestName = 255;

    public static DiskTree Read(Stream stream, string root, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        using var reader = new BinaryReader(new BufferedStream(stream, 1 << 16));
        var tree = new DiskTreeBuilder(root);
        var shared = new SharedFiles();
        var categories = new List<FileCategory?> { null };
        var name = new char[LongestName];
        try
        {
            while (true)
            {
                switch ((ScanMessage)reader.ReadByte())
                {
                    case ScanMessage.Progress:
                        progress.Report(new ScanProgress(reader.ReadInt32(), Math.Clamp(reader.ReadDouble(), 0, 99)));
                        break;
                    case ScanMessage.Node:
                        cancellation.ThrowIfCancellationRequested();
                        ReadNode();
                        break;
                    case ScanMessage.End when reader.ReadInt32() == tree.Count:
                        shared.CountOnce(tree);
                        return tree.Build();
                    default:
                        throw new InvalidDataException("The scan is damaged.");
                }
            }
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("The scan is damaged.", error);
        }

        void ReadNode()
        {
            var parent = reader.ReadInt32();
            var kinds = (NodeKinds)reader.ReadByte();
            var size = Math.Max(0, reader.ReadInt64());
            var modified = reader.ReadInt64();
            var sharedId = reader.ReadInt64();
            var letters = name.AsSpan(0, Math.Min((int)reader.ReadUInt16(), LongestName));
            reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(letters));
            var category = parent >= 0 && parent < categories.Count ? categories[parent] : null;
            var date = modified > 0 && modified < DateTime.MaxValue.ToFileTimeUtc() ? DateTime.FromFileTimeUtc(modified) : default;
            if ((kinds & NodeKinds.Folder) != 0)
            {
                tree.AddFolder(parent, letters, date);
                categories.Add(FileClassifier.OfFolder(letters, category, parent == DiskTree.Root));
                return;
            }

            var isNtfsItself = parent == DiskTree.Root && letters is ['$', ..];
            var node = tree.AddFile(
                parent, letters, size, date, isNtfsItself ? FileCategory.System : FileClassifier.OfFile(letters, category), kinds);
            categories.Add(null);
            if (sharedId != 0)
            {
                shared.IsNew(sharedId, node);
            }
        }
    }
}

internal enum ScanMessage : byte
{
    Progress = 1,
    Node = 2,
    End = 3,
}
