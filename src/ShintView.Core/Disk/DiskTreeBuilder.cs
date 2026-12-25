namespace ShintView.Core.Disk;

public sealed class DiskTreeBuilder
{
    private const int CategoryCount = 8;

    private readonly List<int> _parents = [-1];
    private readonly List<long> _sizes = [0];
    private readonly List<long> _modified = [0];
    private readonly List<int> _nameStarts = [0];
    private readonly List<char> _names = [];
    private readonly List<FileCategory> _categories = [FileCategory.Other];
    private readonly List<bool> _folders = [true];

    public DiskTreeBuilder(string rootName)
    {
        _names.AddRange(rootName);
        _nameStarts.Add(_names.Count);
    }

    public int AddFolder(int parent, string name, DateTime modified) =>
        Add(parent, name, 0, modified, FileCategory.Other, isFolder: true);

    public int AddFile(int parent, string name, long size, DateTime modified, FileCategory category) =>
        Add(parent, name, size, modified, category, isFolder: false);

    public DiskTree Build()
    {
        var count = _parents.Count;
        var parents = _parents.ToArray();
        var sizes = _sizes.ToArray();
        var categories = _categories.ToArray();
        var folders = _folders.ToArray();

        AddUpFolders(parents, sizes, categories, folders);

        var childCounts = new int[count];
        for (var node = 1; node < count; node++)
        {
            childCounts[parents[node]]++;
        }

        var childStarts = new int[count];
        for (var node = 1; node < count; node++)
        {
            childStarts[node] = childStarts[node - 1] + childCounts[node - 1];
        }

        var next = (int[])childStarts.Clone();
        var children = new int[count - 1];
        for (var node = 1; node < count; node++)
        {
            children[next[parents[node]]++] = node;
        }

        for (var node = 0; node < count; node++)
        {
            children.AsSpan(childStarts[node], childCounts[node]).Sort((a, b) =>
            {
                var bySize = sizes[b].CompareTo(sizes[a]);
                return bySize != 0 ? bySize : a.CompareTo(b);
            });
        }

        return new DiskTree(
            parents,
            childStarts,
            childCounts,
            children,
            sizes,
            [.. _modified],
            [.. _nameStarts],
            [.. _names],
            categories,
            folders);
    }

    private static void AddUpFolders(int[] parents, long[] sizes, FileCategory[] categories, bool[] folders)
    {
        var slots = new int[parents.Length];
        var folderCount = 0;
        for (var node = 0; node < parents.Length; node++)
        {
            slots[node] = folders[node] ? folderCount++ : -1;
        }

        var totals = new long[folderCount * CategoryCount];

        for (var node = parents.Length - 1; node >= 0; node--)
        {
            if (folders[node])
            {
                categories[node] = Largest(totals.AsSpan(slots[node] * CategoryCount, CategoryCount));
            }

            if (node == DiskTree.Root)
            {
                break;
            }

            var parent = parents[node];
            sizes[parent] += sizes[node];
            var target = totals.AsSpan(slots[parent] * CategoryCount, CategoryCount);
            if (!folders[node])
            {
                target[(int)categories[node]] += sizes[node];
                continue;
            }

            var source = totals.AsSpan(slots[node] * CategoryCount, CategoryCount);
            for (var category = 0; category < CategoryCount; category++)
            {
                target[category] += source[category];
            }
        }
    }

    private static FileCategory Largest(ReadOnlySpan<long> totals)
    {
        var best = (int)FileCategory.Other;
        for (var category = 0; category < totals.Length; category++)
        {
            if (totals[category] > totals[best])
            {
                best = category;
            }
        }

        return (FileCategory)best;
    }

    private int Add(int parent, string name, long size, DateTime modified, FileCategory category, bool isFolder)
    {
        if (parent < 0 || parent >= _parents.Count || !_folders[parent])
        {
            throw new ArgumentOutOfRangeException(nameof(parent), "The parent must be a folder that was already added.");
        }

        _parents.Add(parent);
        _sizes.Add(size);
        _modified.Add(modified.Ticks);
        _names.AddRange(name);
        _nameStarts.Add(_names.Count);
        _categories.Add(category);
        _folders.Add(isFolder);
        return _parents.Count - 1;
    }
}
