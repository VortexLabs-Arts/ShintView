using System.Runtime.InteropServices;

namespace ShintView.Core.Disk;

public sealed record PastScan(DateTime Time, IReadOnlyDictionary<ulong, long> Sizes);

public static class ScanMemory
{
    public const long MinimumGrowth = 10L << 20;

    private const uint Format = 0x31565353;
    private const long SmallestKept = 1L << 20;
    private const double Explained = 0.5;
    private const int MaximumEntries = 20_000_000;
    private static readonly TimeSpan KeptAtLeast = TimeSpan.FromHours(1);

    // Only fingerprints of the paths are kept: this file reveals no name.
    public static void Save(string path, DiskTree tree, DateTime now, CancellationToken cancellation)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".new";
        using (var file = new BinaryWriter(File.Create(temporary)))
        {
            var entries = new List<Entry>();
            Visit(tree, DiskTree.Root, 0, (_, key, size) => entries.Add(new Entry(key, size)));
            file.Write(Format);
            file.Write(now.ToUniversalTime().Ticks);
            file.Write(entries.Count);
            file.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(entries)));
        }

        if (cancellation.IsCancellationRequested)
        {
            File.Delete(temporary);
            throw new OperationCanceledException(cancellation);
        }

        File.Move(temporary, path, overwrite: true);
    }

    public static PastScan? Load(string path)
    {
        try
        {
            using var file = new BinaryReader(File.OpenRead(path));
            if (file.ReadUInt32() != Format)
            {
                return null;
            }

            var time = new DateTime(file.ReadInt64(), DateTimeKind.Utc);
            var count = file.ReadInt32();
            if (count is < 0 or > MaximumEntries)
            {
                return null;
            }

            var entries = new Entry[count];
            file.BaseStream.ReadExactly(MemoryMarshal.AsBytes(entries.AsSpan()));
            var sizes = new Dictionary<ulong, long>(count);
            foreach (var entry in entries)
            {
                sizes[entry.Key] = entry.Size;
            }

            return new PastScan(time, sizes);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public static bool IsWorthReplacing(PastScan? past, DateTime now) => past is null || now - past.Time >= KeptAtLeast || past.Time > now;

    public static IReadOnlyList<(int Node, long Growth)> Grown(DiskTree tree, PastScan past)
    {
        var growths = new Dictionary<int, (long Growth, bool IsNew)>();
        Visit(tree, DiskTree.Root, 0, (node, key, size) =>
        {
            var isKnown = past.Sizes.TryGetValue(key, out var before);
            if (size - before >= MinimumGrowth)
            {
                growths[node] = (size - before, !isKnown);
            }
        });

        var found = new List<(int Node, long Growth)>();
        Explain(DiskTree.Root);
        return [.. found.OrderByDescending(item => item.Growth)];

        void Explain(int node)
        {
            if (!growths.TryGetValue(node, out var here))
            {
                return;
            }

            var grown = tree.Children(node).ToArray().Where(growths.ContainsKey).ToArray();
            if (node != DiskTree.Root && (here.IsNew || grown.Sum(child => growths[child].Growth) < Explained * here.Growth))
            {
                found.Add((node, here.Growth));
                return;
            }

            foreach (var child in grown)
            {
                Explain(child);
            }
        }
    }

    private static void Visit(DiskTree tree, int node, ulong parentKey, Action<int, ulong, long> see)
    {
        var waiting = new Stack<(int Node, ulong ParentKey)>([(node, parentKey)]);
        while (waiting.TryPop(out var current))
        {
            var key = KeyOf(tree.NameSpan(current.Node), current.ParentKey);
            see(current.Node, key, tree.Size(current.Node));
            foreach (var child in tree.Children(current.Node))
            {
                if (tree.Size(child) < SmallestKept)
                {
                    break;
                }

                waiting.Push((child, key));
            }
        }
    }

    private static ulong KeyOf(ReadOnlySpan<char> name, ulong parent)
    {
        const ulong prime = 1099511628211;
        var key = (parent ^ 14695981039346656037) * prime;
        foreach (var letter in name)
        {
            key = (key ^ char.ToUpperInvariant(letter)) * prime;
        }

        return key ^ (key >> 29);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private readonly record struct Entry(ulong Key, long Size);
}
