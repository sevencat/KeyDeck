namespace AHK.Values;

public sealed class AhkArray
{
    readonly List<object?> _items = new();

    public int Length => _items.Count;

    public IReadOnlyList<object?> Items => _items;

    static long ToZeroBased(long oneBasedIndex, int length)
    {
        return oneBasedIndex > 0 ? oneBasedIndex - 1 : length + oneBasedIndex;
    }

    public bool Has(long oneBasedIndex)
    {
        long zeroBased = ToZeroBased(oneBasedIndex, _items.Count);
        return zeroBased >= 0 && zeroBased < _items.Count;
    }

    public object? Get(long oneBasedIndex, int line = 0, int column = 0)
    {
        long zeroBased = ToZeroBased(oneBasedIndex, _items.Count);
        if (zeroBased < 0 || zeroBased >= _items.Count)
            return string.Empty;
        return _items[(int)zeroBased];
    }

    public void Set(long oneBasedIndex, object? value, int line = 0, int column = 0)
    {
        long zeroBased = oneBasedIndex > 0 ? oneBasedIndex - 1 : _items.Count + oneBasedIndex;
        if (zeroBased < 0)
            throw new AhkException("Array index is out of range.", line, column);
        if (zeroBased > 10_000_000)
            throw new AhkException("Array index is too large.", line, column);

        while (_items.Count <= zeroBased)
            _items.Add(string.Empty);
        _items[(int)zeroBased] = value;
    }

    public void Push(object? value) => _items.Add(value);

    public object? Pop()
    {
        if (_items.Count == 0)
            return string.Empty;
        object? value = _items[^1];
        _items.RemoveAt(_items.Count - 1);
        return value;
    }

    public void InsertAt(long oneBasedIndex, IReadOnlyList<object?> values)
    {
        int position;
        if (oneBasedIndex > 0)
            position = (int)Math.Min(oneBasedIndex - 1, _items.Count);
        else if (oneBasedIndex < 0)
            position = Math.Clamp(_items.Count + (int)oneBasedIndex + 1, 0, _items.Count);
        else
            position = 0;

        _items.InsertRange(position, values);
    }

    public void RemoveAt(long oneBasedIndex, long count = 1)
    {
        if (count <= 0)
            return;

        long zeroBased = oneBasedIndex > 0 ? oneBasedIndex - 1 : _items.Count + oneBasedIndex;
        if (zeroBased < 0 || zeroBased >= _items.Count)
            return;

        int start = (int)zeroBased;
        int removeCount = (int)Math.Min(count, _items.Count - start);
        _items.RemoveRange(start, removeCount);
    }

    public void Clear() => _items.Clear();

    public void Resize(int newLength)
    {
        if (newLength < 0)
            throw new AhkException("Array length cannot be negative.");

        while (_items.Count > newLength)
            _items.RemoveAt(_items.Count - 1);
        while (_items.Count < newLength)
            _items.Add(string.Empty);
    }

    public AhkArray Clone()
    {
        var clone = new AhkArray();
        clone._items.AddRange(_items);
        return clone;
    }
}
