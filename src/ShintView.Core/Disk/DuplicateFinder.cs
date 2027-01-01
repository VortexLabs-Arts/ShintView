using System.Security.Cryptography;
using ShintView.Core.Services;

namespace ShintView.Core.Disk;

public static class DuplicateFinder
{
    public const long MinimumSize = 1L << 20;
    private const int SampleLength = 1 << 16;
    private const int BufferLength = 1 << 20;

    public static IReadOnlyList<FoundItem> Find(
        DiskTree tree, ProtectedPlaces places, IProgress<double>? progress, CancellationToken cancellation)
    {
        var sameSizes = DiskFinder.Files(tree, MinimumSize)
            .Where(node => !tree.Is(node, NodeKinds.OnlineOnly | NodeKinds.Link) && !places.IsLocked(tree.FullPath(node)))
            .GroupBy(tree.Size)
            .Where(group => group.Count() > 1)
            .OrderByDescending(group => group.Key)
            .ToArray();
        var total = Math.Max(1, sameSizes.Sum(group => group.Key * group.Count()));
        long finished = 0;
        long done = 0;
        var copies = new List<FoundItem>();
        var groups = 0;
        foreach (var sameSize in sameSizes)
        {
            foreach (var candidates in Split(Split([.. sameSize], Sample), Fingerprint))
            {
                groups++;
                copies.AddRange(candidates
                    .OrderBy(node => tree.Modified(node))
                    .Select((node, index) => DiskFinder.Describe(tree, node) with { Copy = new CopyOf(groups, index + 1, candidates.Count) }));
            }

            finished += sameSize.Key * sameSize.Count();
            done = finished;
            progress?.Report(100.0 * done / total);
        }

        return copies;

        string? Sample(int node) => Read(node, stream =>
        {
            var start = new byte[SampleLength];
            var length = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
            return $"{stream.Length} {Convert.ToHexString(SHA256.HashData(start.AsSpan(0, length)))}";
        });

        string? Fingerprint(int node) => Read(node, stream =>
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[BufferLength];
            for (int length; (length = stream.Read(buffer)) > 0;)
            {
                cancellation.ThrowIfCancellationRequested();
                hash.AppendData(buffer, 0, length);
                done += length;
                progress?.Report(100.0 * done / total);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        });

        string? Read(int node, Func<FileStream, string> read)
        {
            cancellation.ThrowIfCancellationRequested();
            var path = tree.FullPath(node);
            try
            {
                if (OnlineFiles.IsOnlineOnly(File.GetAttributes(path)))
                {
                    return null;
                }

                using var stream = Open(path);
                return read(stream);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    public static bool AreSame(string first, string second)
    {
        try
        {
            if (OnlineFiles.IsOnlineOnly(File.GetAttributes(first)) || OnlineFiles.IsOnlineOnly(File.GetAttributes(second)))
            {
                return false;
            }

            using var one = Open(first);
            using var other = Open(second);
            if (one.Length != other.Length)
            {
                return false;
            }

            var left = new byte[BufferLength];
            var right = new byte[BufferLength];
            for (int length; (length = one.ReadAtLeast(left, BufferLength, throwOnEndOfStream: false)) > 0;)
            {
                if (other.ReadAtLeast(right, length, throwOnEndOfStream: false) != length
                    || !left.AsSpan(0, length).SequenceEqual(right.AsSpan(0, length)))
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static IReadOnlyList<FoundItem> Renumber(IReadOnlyList<FoundItem> items)
    {
        var counts = items.Where(item => item.Copy is not null).CountBy(item => item.Copy!.Group).ToDictionary();
        var numbers = new Dictionary<int, int>();
        return
        [
            .. items.Where(item => item.Copy is not { } copy || counts[copy.Group] > 1).Select(item =>
            {
                if (item.Copy is not { } copy)
                {
                    return item;
                }

                numbers[copy.Group] = numbers.GetValueOrDefault(copy.Group) + 1;
                return item with { Copy = copy with { Number = numbers[copy.Group], Count = counts[copy.Group] } };
            }),
        ];
    }

    private static FileStream Open(string path) => new(
        path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0, FileOptions.SequentialScan);

    private static List<List<int>> Split(IReadOnlyList<int> nodes, Func<int, string?> key) => Split([nodes], key);

    private static List<List<int>> Split(IEnumerable<IReadOnlyList<int>> groups, Func<int, string?> key) =>
    [
        .. groups.SelectMany(group => group
            .GroupBy(key)
            .Where(same => same.Key is not null && same.Count() > 1)
            .Select(same => same.ToList())),
    ];
}
