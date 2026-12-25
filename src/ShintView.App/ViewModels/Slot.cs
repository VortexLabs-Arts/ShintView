using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ShintView.App.ViewModels;

public abstract partial class Slot<T>(string key, T content) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty]
    public partial T Content { get; set; } = content;

    public override string ToString() => $"{Content}";
}

public static class SlotList
{
    public static void Update<T, TSlot>(
        this ObservableCollection<TSlot> slots, IReadOnlyList<(string Key, T Content)> rows, Func<string, T, TSlot> create)
        where TSlot : Slot<T>
    {
        var kept = rows.Select(row => row.Key).ToHashSet();
        for (var index = slots.Count - 1; index >= 0; index--)
        {
            if (!kept.Contains(slots[index].Key))
            {
                slots.RemoveAt(index);
            }
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var (key, content) = rows[index];
            var current = index;
            while (current < slots.Count && slots[current].Key != key)
            {
                current++;
            }

            if (current == slots.Count)
            {
                slots.Insert(index, create(key, content));
                continue;
            }

            if (current != index)
            {
                slots.Move(current, index);
            }

            slots[index].Content = content;
        }
    }
}
