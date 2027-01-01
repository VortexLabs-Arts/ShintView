using System.Globalization;
using ShintView.Core.Services;

namespace ShintView.Core.Disk;

public enum DiskSort
{
    Size,
    Date,
    Name,
}

public sealed record DiskOrder(DiskSort Sort, bool IsDescending)
{
    private const CompareOptions LikeWindows = CompareOptions.IgnoreCase | CompareOptions.NumericOrdering;

    public static DiskOrder BiggestFirst { get; } = new(DiskSort.Size, IsDescending: true);

    public DiskOrder Press(DiskSort sort) => new(sort, sort == Sort ? !IsDescending : sort != DiskSort.Name);

    public IComparer<int> Of(DiskTree tree) => Comparer<int>.Create((one, other) =>
    {
        var result = Sort switch
        {
            DiskSort.Size => tree.Size(one).CompareTo(tree.Size(other)),
            DiskSort.Date => tree.Modified(one).CompareTo(tree.Modified(other)),
            _ => Compare(tree.NameSpan(one), tree.NameSpan(other)),
        };
        return result == 0 ? one.CompareTo(other) : IsDescending ? -result : result;
    });

    // Copies of one file stay together, and what is unknown stays last.
    public IReadOnlyList<FoundItem> Of(IReadOnlyList<FoundItem> items)
    {
        if (this == BiggestFirst)
        {
            return items;
        }

        var groups = items.Index().GroupBy(one => one.Item.Copy is { } copy ? copy.Group : -one.Index)
            .Select(group => group.Select(one => one.Item).ToArray());
        var known = Sort switch
        {
            DiskSort.Size => groups.OrderBy(group => SizeOf(group[0]) == 0),
            DiskSort.Date => groups.OrderBy(group => group[0].Modified is null),
            _ => groups.OrderBy(_ => 0),
        };
        var comparer = Comparer<FoundItem>.Create((one, other) => Sort switch
        {
            DiskSort.Size => SizeOf(one).CompareTo(SizeOf(other)),
            DiskSort.Date => Nullable.Compare(one.Modified, other.Modified),
            _ => Compare(one.Name, other.Name),
        });
        return [.. (IsDescending ? known.ThenByDescending(First, comparer) : known.ThenBy(First, comparer)).SelectMany(group => group)];

        static FoundItem First(FoundItem[] group) => group[0];

        static long SizeOf(FoundItem item) => item.Growth ?? item.Size;
    }

    private static int Compare(ReadOnlySpan<char> one, ReadOnlySpan<char> other) =>
        CultureInfo.InvariantCulture.CompareInfo.Compare(one, other, LikeWindows);
}
