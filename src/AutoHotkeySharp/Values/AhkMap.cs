namespace AHK.Values;

public sealed class AhkMap
{
    readonly List<KeyValuePair<object?, object?>> _entries = new();

    public bool CaseSensitive { get; set; } = true;

    public int Count => _entries.Count;

    public IReadOnlyList<KeyValuePair<object?, object?>> Entries => _entries;

    public bool Has(object? key) => FindIndex(key) >= 0;

    public bool TryGet(object? key, out object? value)
    {
        int index = FindIndex(key);
        if (index >= 0)
        {
            value = _entries[index].Value;
            return true;
        }

        value = null;
        return false;
    }

    public object? Get(object? key, object? defaultValue = null)
    {
        return TryGet(key, out object? value) ? value : defaultValue;
    }

    public void Set(object? key, object? value)
    {
        int index = FindIndex(key);
        if (index >= 0)
            _entries[index] = new KeyValuePair<object?, object?>(_entries[index].Key, value);
        else
            _entries.Add(new KeyValuePair<object?, object?>(key, value));
    }

    public object? Delete(object? key)
    {
        int index = FindIndex(key);
        if (index < 0)
            return string.Empty;
        object? value = _entries[index].Value;
        _entries.RemoveAt(index);
        return value;
    }

    public void Clear() => _entries.Clear();

    public AhkMap Clone()
    {
        var clone = new AhkMap { CaseSensitive = CaseSensitive };
        clone._entries.AddRange(_entries);
        return clone;
    }

    public bool TryRenameKey(object? oldKey, object? newKey)
    {
        int index = FindIndex(oldKey);
        if (index < 0)
            return false;
        _entries[index] = new KeyValuePair<object?, object?>(newKey, _entries[index].Value);
        return true;
    }

    int FindIndex(object? key)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (KeysEqual(_entries[i].Key, key))
                return i;
        }
        return -1;
    }

    bool KeysEqual(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left is string leftString && right is string rightString)
        {
            return string.Equals(
                leftString,
                rightString,
                CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        }

        if (left is long or double && right is long or double)
            return AhkValueOps.NumericEquals(left, right);

        return false;
    }
}
