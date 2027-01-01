using System.Collections.Concurrent;

namespace ShintView.Core.Disk;

public sealed class SortedFolders(DiskTree tree, DiskOrder order)
{
    private readonly ConcurrentDictionary<int, int[]> _sorted = [];

    public ReadOnlySpan<int> Children(int folder) => IsKept(folder) ? tree.Children(folder) : _sorted[folder];

    public int CountToSort(IEnumerable<int> folders) =>
        folders.Where(folder => !IsKept(folder) && !_sorted.ContainsKey(folder)).Sum(folder => tree.Children(folder).Length);

    public void Sort(IEnumerable<int> folders)
    {
        var comparer = order.Of(tree);
        foreach (var folder in folders.Where(folder => !IsKept(folder) && !_sorted.ContainsKey(folder)))
        {
            var children = tree.Children(folder).ToArray();
            children.AsSpan().Sort(comparer.Compare);
            _sorted[folder] = children;
        }
    }

    private bool IsKept(int folder) => order == DiskOrder.BiggestFirst || tree.Children(folder).Length < 2;
}
