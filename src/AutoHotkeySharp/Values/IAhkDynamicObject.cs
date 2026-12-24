namespace AHK.Values;

/// <summary>
/// Host object exposed to scripts (for example a Gui window or control wrapper).
/// Members, methods and indexes are resolved dynamically by the interpreter.
/// </summary>
public interface IAhkDynamicObject
{
    object? GetMember(string name);

    void SetMember(string name, object? value);

    object? InvokeMember(string name, object?[] arguments);

    object? GetIndex(object? key);

    void SetIndex(object? key, object? value);
}
