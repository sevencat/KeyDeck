using AHK.Runtime;

namespace AHK.Values;

public sealed class AhkFunction
{
    public string Name { get; }

    internal ScriptFunction? UserFunction { get; }

    internal string? BuiltinName { get; }

    internal AhkFunction(string name, ScriptFunction? userFunction, string? builtinName)
    {
        Name = name;
        UserFunction = userFunction;
        BuiltinName = builtinName;
    }

    internal static AhkFunction ForUser(string name, ScriptFunction function) => new(name, function, null);

    internal static AhkFunction ForBuiltin(string name) => new(name, null, name);
}
