using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed class FoundRows(IReadOnlyList<FoundItem> items, Func<FoundItem, FoundRow> describe) : VirtualRows<FoundRow>
{
    public override int Count => items.Count;

    public override FoundRow this[int index] => describe(items[index]);

    protected override int IndexOf(FoundRow row)
    {
        for (var index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index], row.Item))
            {
                return index;
            }
        }

        return -1;
    }
}
