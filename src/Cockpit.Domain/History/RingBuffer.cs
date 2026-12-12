namespace Cockpit.Domain.History;

/// <summary>Fixed-capacity buffer that drops the oldest item when full.</summary>
public sealed class RingBuffer<T>(int capacity)
{
    private readonly T[] _items = new T[capacity];
    private int _start;

    public int Count { get; private set; }

    public void Push(T item)
    {
        if (Count < _items.Length)
        {
            _items[(_start + Count) % _items.Length] = item;
            Count++;
            return;
        }
        _items[_start] = item;
        _start = (_start + 1) % _items.Length;
    }

    public IReadOnlyList<T> Snapshot()
    {
        var result = new T[Count];
        for (int i = 0; i < Count; i++) result[i] = _items[(_start + i) % _items.Length];
        return result;
    }
}
