namespace ShintView.Core.Disk;

public sealed class SharedFiles
{
    private readonly Dictionary<long, int> _seen = [];
    private readonly Dictionary<int, List<int>> _others = [];

    public bool IsNew(long id, int node)
    {
        if (_seen.TryAdd(id, node))
        {
            return true;
        }

        var first = _seen[id];
        if (!_others.TryGetValue(first, out var others))
        {
            _others[first] = others = [];
        }

        others.Add(node);
        return false;
    }

    public void CountOnce(DiskTreeBuilder tree)
    {
        foreach (var (first, others) in _others)
        {
            tree.CountOnce([first, .. others]);
        }
    }
}
