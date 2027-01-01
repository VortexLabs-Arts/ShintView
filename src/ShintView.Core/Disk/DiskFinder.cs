using ShintView.Core.Services;

namespace ShintView.Core.Disk;

public static class DiskFinder
{
    public const int LargestCount = 20;
    public const long LargeSize = 1L << 30;

    public static IReadOnlyList<FoundItem> Largest(DiskTree tree) =>
        Describe(tree, Files(tree, 1).OrderByDescending(tree.Size).Take(LargestCount));

    public static IReadOnlyList<FoundItem> LargeAndOld(DiskTree tree, DateTime now) => Describe(
        tree, Files(tree, LargeSize).Where(node => tree.Modified(node) < now.AddYears(-1)).OrderByDescending(tree.Size));

    public static IReadOnlyList<FoundItem> Inside(DiskTree tree, string folder) =>
        tree.Find(folder) is { } found ? Describe(tree, tree.Children(found).ToArray().Where(node => tree.Size(node) > 0)) : [];

    public static IReadOnlyList<(FileCategory Category, long Size)> ByCategory(DiskTree tree)
    {
        var sizes = new Dictionary<FileCategory, long>();
        foreach (var node in Files(tree, 1))
        {
            sizes[tree.Category(node)] = sizes.GetValueOrDefault(tree.Category(node)) + tree.Size(node);
        }

        return [.. sizes.OrderByDescending(pair => pair.Value).Select(pair => (pair.Key, pair.Value))];
    }

    public static IEnumerable<int> Files(DiskTree tree, long minimumSize, bool includesFolders = false)
    {
        var excluded = includesFolders ? NodeKinds.Removed : NodeKinds.Folder | NodeKinds.Removed;
        for (var node = 1; node < tree.Count; node++)
        {
            if (!tree.Is(node, excluded) && tree.Size(node) >= minimumSize)
            {
                yield return node;
            }
        }
    }

    public static FoundItem Describe(DiskTree tree, int node) => new(
        tree.Name(node), tree.FolderPath(node), tree.Size(node), tree.Modified(node), tree.Category(node)) { Node = node };

    private static FoundItem[] Describe(DiskTree tree, IEnumerable<int> nodes) => [.. nodes.Select(node => Describe(tree, node))];
}
