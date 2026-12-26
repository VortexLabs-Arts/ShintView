using System.Collections;

namespace ShintView.Core.Measures;

public sealed class MeasureHistory : IReadOnlyList<SystemSnapshot>
{
    public const int Capacity = 3600;

    private readonly SystemSnapshot[] _items = new SystemSnapshot[Capacity];
    private int _start;

    public int Count { get; private set; }

    public SystemSnapshot this[int index] => index >= 0 && index < Count
        ? _items[(_start + index) % Capacity]
        : throw new ArgumentOutOfRangeException(nameof(index));

    public void Add(SystemSnapshot snapshot)
    {
        if (Count < Capacity)
        {
            _items[Count++] = snapshot;
            return;
        }

        _items[_start] = snapshot;
        _start = (_start + 1) % Capacity;
    }

    public IEnumerator<SystemSnapshot> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
