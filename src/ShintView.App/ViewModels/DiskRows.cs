using ShintView.App.Theme;
using ShintView.Core.Disk;

namespace ShintView.App.ViewModels;

public sealed record DiskRow(int Node, int Depth, string Name, string Size, string Date, double Percent, bool IsFolder, bool IsExpanded)
{
    public double Indent => Depth * 16;

    public override string ToString() => $"{Name}, {Size}";
}

public sealed class DiskRows : VirtualRows<DiskRow>
{
    private readonly DiskTree _tree;
    private readonly SortedFolders _folders;
    private readonly IReadOnlySet<int> _expanded;
    private readonly long _whole;
    private readonly List<(int Node, int Depth)> _lines = [];

    public DiskRows(DiskTree tree, SortedFolders folders, int folder, IReadOnlySet<int> expanded)
    {
        _tree = tree;
        _folders = folders;
        _expanded = expanded;
        _whole = tree.Size(folder);
        Add(folder, 0);
    }

    public override int Count => _lines.Count;

    public override DiskRow this[int index]
    {
        get
        {
            var (node, depth) = _lines[index];
            return new DiskRow(
                node,
                depth,
                _tree.Name(node),
                Texts.Format.Size(_tree.Size(node)),
                Texts.Format.Date(_tree.Modified(node)),
                _whole > 0 ? 100.0 * _tree.Size(node) / _whole : 0,
                _tree.IsFolder(node),
                _expanded.Contains(node));
        }
    }

    public DiskRow? Of(int? node) => _lines.FindIndex(line => line.Node == node) is >= 0 and var index ? this[index] : null;

    protected override int IndexOf(DiskRow row) => _lines.IndexOf((row.Node, row.Depth));

    private void Add(int folder, int depth)
    {
        foreach (var node in _folders.Children(folder))
        {
            _lines.Add((node, depth));
            if (_expanded.Contains(node))
            {
                Add(node, depth + 1);
            }
        }
    }
}
