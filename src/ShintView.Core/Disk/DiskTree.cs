namespace ShintView.Core.Disk;

public sealed class DiskTree
{
    public const int Root = 0;

    private readonly int[] _parents;
    private readonly int[] _childStarts;
    private readonly int[] _childCounts;
    private readonly int[] _children;
    private readonly long[] _sizes;
    private readonly long[] _modified;
    private readonly int[] _nameStarts;
    private readonly char[] _names;
    private readonly FileCategory[] _categories;
    private readonly bool[] _folders;

    internal DiskTree(
        int[] parents,
        int[] childStarts,
        int[] childCounts,
        int[] children,
        long[] sizes,
        long[] modified,
        int[] nameStarts,
        char[] names,
        FileCategory[] categories,
        bool[] folders)
    {
        _parents = parents;
        _childStarts = childStarts;
        _childCounts = childCounts;
        _children = children;
        _sizes = sizes;
        _modified = modified;
        _nameStarts = nameStarts;
        _names = names;
        _categories = categories;
        _folders = folders;
    }

    public int Count => _parents.Length;

    public int Parent(int node) => _parents[node];

    public ReadOnlySpan<int> Children(int node) => _children.AsSpan(_childStarts[node], _childCounts[node]);

    public long Size(int node) => _sizes[node];

    public DateTime Modified(int node) => new(_modified[node], DateTimeKind.Utc);

    public bool IsFolder(int node) => _folders[node];

    public FileCategory Category(int node) => _categories[node];

    public string Name(int node)
    {
        var start = _nameStarts[node];
        return new string(_names, start, _nameStarts[node + 1] - start);
    }

    public string FullPath(int node)
    {
        var parts = new Stack<string>();
        for (var current = node; current != Root; current = _parents[current])
        {
            parts.Push(Name(current));
        }

        return Name(Root) + string.Join('\\', parts);
    }

    public string FolderPath(int node) => node == Root ? Name(Root) : FullPath(_parents[node]);
}
