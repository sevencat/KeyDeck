using AHK.Runtime;

namespace AHK;

public delegate object? AhkBuiltinFunction(ScriptRuntimeContext context, object?[] args);

public sealed class ScriptRuntimeContext
{
    internal ScriptRuntimeContext(Interpreter interpreter)
    {
        Interpreter = interpreter;
    }

    internal Interpreter Interpreter { get; }

    public ScriptOptions Options => Interpreter.Options;

    public CancellationToken CancellationToken => Interpreter.CancellationToken;

    public int LineNumber => Interpreter.CurrentLine;

    public int ColumnNumber => Interpreter.CurrentColumn;
}

public sealed class BuiltinFunctionRegistry
{
    sealed class BuiltinEntry
    {
        public BuiltinEntry(AhkBuiltinFunction handler, int minArgs, int maxArgs)
        {
            Handler = handler;
            MinArgs = minArgs;
            MaxArgs = maxArgs;
        }

        public AhkBuiltinFunction Handler { get; }

        public int MinArgs { get; }

        public int MaxArgs { get; }
    }

    readonly Dictionary<string, BuiltinEntry> _functions = new(StringComparer.OrdinalIgnoreCase);

    public void Register(string name, AhkBuiltinFunction handler, int minArgs = 0, int maxArgs = int.MaxValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(handler);
        if (minArgs < 0)
            throw new ArgumentOutOfRangeException(nameof(minArgs), minArgs, "Minimum argument count cannot be negative.");
        if (maxArgs < minArgs)
            throw new ArgumentOutOfRangeException(nameof(maxArgs), maxArgs, "Maximum argument count cannot be less than the minimum.");

        _functions[name] = new BuiltinEntry(handler, minArgs, maxArgs);
    }

    public bool Contains(string name) => name is not null && _functions.ContainsKey(name);

    public IReadOnlyCollection<string> Names => _functions.Keys;

    internal bool TryGet(string name, out AhkBuiltinFunction? handler, out int minArgs, out int maxArgs)
    {
        if (_functions.TryGetValue(name, out BuiltinEntry? entry))
        {
            handler = entry.Handler;
            minArgs = entry.MinArgs;
            maxArgs = entry.MaxArgs;
            return true;
        }

        handler = null;
        minArgs = 0;
        maxArgs = 0;
        return false;
    }
}
