namespace AHK.Values;

public sealed class AhkObject
{
    readonly Dictionary<string, object?> _properties = new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> _order = new();

    public bool TryGetProperty(string name, out object? value) => _properties.TryGetValue(name, out value);

    public bool HasProperty(string name) => _properties.ContainsKey(name);

    public void SetProperty(string name, object? value)
    {
        if (!_properties.ContainsKey(name))
            _order.Add(name);
        _properties[name] = value;
    }

    public bool DeleteProperty(string name)
    {
        if (!_properties.Remove(name))
            return false;
        _order.RemoveAll(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));
        return true;
    }

    public IEnumerable<KeyValuePair<string, object?>> EnumerateOwnProperties()
    {
        foreach (string key in _order)
            yield return new KeyValuePair<string, object?>(key, _properties[key]);
    }

    public void Clear()
    {
        _properties.Clear();
        _order.Clear();
    }

    public AhkObject Clone()
    {
        var clone = new AhkObject();
        foreach (string key in _order)
            clone.SetProperty(key, _properties[key]);
        return clone;
    }
}
