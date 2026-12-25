using System.Collections;
using ShintView.App.Theme;
using ShintView.Core.Disk;

namespace ShintView.App.ViewModels;

public sealed record DiskRow(int Node, int Depth, string Name, string Size, double Percent, bool IsFolder, bool IsExpanded)
{
    public double Indent => Depth * 16;

    public override string ToString() => $"{Name}, {Size}";
}

public sealed class DiskRows : IReadOnlyList<DiskRow>, IList
{
    private readonly DiskTree _tree;
    private readonly IReadOnlySet<int> _expanded;
    private readonly long _whole;
    private readonly List<(int Node, int Depth)> _lines = [];

    public DiskRows(DiskTree tree, int folder, IReadOnlySet<int> expanded)
    {
        _tree = tree;
        _expanded = expanded;
        _whole = tree.Size(folder);
        Add(folder, 0);
    }

    public int Count => _lines.Count;

    bool IList.IsFixedSize => true;

    bool IList.IsReadOnly => true;

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    public DiskRow this[int index]
    {
        get
        {
            var (node, depth) = _lines[index];
            return new DiskRow(
                node,
                depth,
                _tree.Name(node),
                Texts.Format.Size(_tree.Size(node)),
                _whole > 0 ? 100.0 * _tree.Size(node) / _whole : 0,
                _tree.IsFolder(node),
                _expanded.Contains(node));
        }
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw new NotSupportedException();
    }

    public DiskRow? Of(int? node) => _lines.FindIndex(line => line.Node == node) is >= 0 and var index ? this[index] : null;

    public IEnumerator<DiskRow> GetEnumerator() => Enumerable.Range(0, Count).Select(index => this[index]).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    int IList.IndexOf(object? value) => value is DiskRow row ? _lines.IndexOf((row.Node, row.Depth)) : -1;

    bool IList.Contains(object? value) => ((IList)this).IndexOf(value) >= 0;

    void ICollection.CopyTo(Array array, int index)
    {
        foreach (var row in this)
        {
            array.SetValue(row, index++);
        }
    }

    int IList.Add(object? value) => throw new NotSupportedException();

    void IList.Clear() => throw new NotSupportedException();

    void IList.Insert(int index, object? value) => throw new NotSupportedException();

    void IList.Remove(object? value) => throw new NotSupportedException();

    void IList.RemoveAt(int index) => throw new NotSupportedException();

    private void Add(int folder, int depth)
    {
        foreach (var node in _tree.Children(folder))
        {
            _lines.Add((node, depth));
            if (_expanded.Contains(node))
            {
                Add(node, depth + 1);
            }
        }
    }
}
