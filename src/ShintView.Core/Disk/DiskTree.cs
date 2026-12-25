namespace ShintView.Core.Disk;

[Flags]
public enum NodeKinds : byte
{
    None,
    Folder = 1,
    OnlineOnly = 2,
    Link = 4,
    Removed = 8,
}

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
    private readonly NodeKinds[] _kinds;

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
        NodeKinds[] kinds)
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
        _kinds = kinds;
    }

    public int Count => _parents.Length;

    public int Parent(int node) => _parents[node];

    public ReadOnlySpan<int> Children(int node) => _children.AsSpan(_childStarts[node], _childCounts[node]);

    public long Size(int node) => _sizes[node];

    public DateTime Modified(int node) => new(_modified[node], DateTimeKind.Utc);

    public bool IsFolder(int node) => Is(node, NodeKinds.Folder);

    public bool Is(int node, NodeKinds kind) => (_kinds[node] & kind) != 0;

    public FileCategory Category(int node) => _categories[node];

    public string Name(int node) => NameSpan(node).ToString();

    public ReadOnlySpan<char> NameSpan(int node) => _names.AsSpan(_nameStarts[node].._nameStarts[node + 1]);

    public string FullPath(int node)
    {
        var parts = new Stack<string>();
        for (var current = node; current != Root; current = _parents[current])
        {
            parts.Push(Name(current));
        }

        return Name(Root) + string.Join('\\', parts);
    }

    public int? Find(string path)
    {
        var node = Root;
        var root = Name(Root);
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        foreach (var part in path[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            var next = -1;
            foreach (var child in Children(node))
            {
                if (NameSpan(child).Equals(part, StringComparison.OrdinalIgnoreCase))
                {
                    next = child;
                    break;
                }
            }

            if (next < 0)
            {
                return null;
            }

            node = next;
        }

        return node;
    }

    public void Remove(int node)
    {
        if (node == Root || Is(node, NodeKinds.Removed))
        {
            return;
        }

        var parent = _parents[node];
        var siblings = _children.AsSpan(_childStarts[parent], _childCounts[parent]);
        var place = siblings.IndexOf(node);
        siblings[(place + 1)..].CopyTo(siblings[place..]);
        _childCounts[parent]--;
        Mark(node);

        for (var folder = parent; ; folder = _parents[folder])
        {
            _sizes[folder] -= _sizes[node];
            if (folder == Root)
            {
                break;
            }

            var level = _children.AsSpan(_childStarts[_parents[folder]], _childCounts[_parents[folder]]);
            for (var index = level.IndexOf(folder); index + 1 < level.Length && _sizes[level[index + 1]] > _sizes[folder]; index++)
            {
                (level[index], level[index + 1]) = (level[index + 1], level[index]);
            }
        }
    }

    public string FolderPath(int node) => node == Root ? Name(Root) : FullPath(_parents[node]);

    private void Mark(int node)
    {
        var waiting = new Stack<int>([node]);
        while (waiting.TryPop(out var current))
        {
            _kinds[current] |= NodeKinds.Removed;
            foreach (var child in Children(current))
            {
                waiting.Push(child);
            }
        }
    }
}
