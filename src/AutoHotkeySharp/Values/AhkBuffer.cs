namespace AHK.Values;

/// <summary>
/// AHK v2 <c>Buffer</c> object: a mutable byte buffer with a <c>Size</c> property.
/// Exposed as a dynamic object so scripts can use <c>Size</c> and index individual bytes.
/// </summary>
public sealed class AhkBuffer : IAhkDynamicObject
{
    byte[] _data;

    public AhkBuffer(int size, byte fillByte = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        _data = new byte[size];
        if (fillByte != 0)
            _data.AsSpan().Fill(fillByte);
    }

    public int Size => _data.Length;

    internal byte[] Data => _data;

    internal void Resize(int size)
    {
        if (size < 0)
            throw new AhkException($"Invalid buffer size: {size}.");
        Array.Resize(ref _data, size);
    }

    public object? GetMember(string name)
    {
        if (name.Equals("Size", StringComparison.OrdinalIgnoreCase))
            return (long)_data.Length;
        throw new AhkException($"No property '{name}' exists on a Buffer.");
    }

    public void SetMember(string name, object? value)
    {
        if (name.Equals("Size", StringComparison.OrdinalIgnoreCase))
        {
            Resize((int)AhkValueOps.ToInteger(value));
            return;
        }
        throw new AhkException($"No property '{name}' exists on a Buffer.");
    }

    public object? InvokeMember(string name, object?[] arguments) =>
        throw new AhkException($"Method '{name}' is not supported on a Buffer.");

    public object? GetIndex(object? key)
    {
        int index = ResolveIndex(key);
        return (long)_data[index];
    }

    public void SetIndex(object? key, object? value)
    {
        int index = ResolveIndex(key);
        _data[index] = unchecked((byte)AhkValueOps.ToInteger(value));
    }

    int ResolveIndex(object? key)
    {
        long index = AhkValueOps.ToInteger(key);
        if (index < 0 || index >= _data.Length)
            throw new AhkException($"Buffer index {index} is out of range (Size = {_data.Length}).");
        return (int)index;
    }
}
