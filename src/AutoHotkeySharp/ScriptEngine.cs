using AHK.Parsing;
using AHK.Runtime;

namespace AHK;

public sealed class ScriptEngine
{
    readonly BuiltinFunctionRegistry _builtins;

    public ScriptEngine()
        : this(CoreBuiltins.CreateRegistry())
    {
    }

    public ScriptEngine(BuiltinFunctionRegistry builtins)
    {
        _builtins = builtins ?? throw new ArgumentNullException(nameof(builtins));
    }

    public BuiltinFunctionRegistry Builtins => _builtins;

    public ScriptValidationResult Validate(string source)
    {
        try
        {
            Parser.Parse(source ?? string.Empty);
            return ScriptValidationResult.Valid();
        }
        catch (AhkException ex)
        {
            return ScriptValidationResult.Invalid(ex.Message, ex.Line, ex.Column);
        }
    }

    public ScriptResult Run(string source, ScriptOptions? options = null, CancellationToken cancellationToken = default)
    {
        var program = Parser.Parse(source ?? string.Empty);
        var interpreter = new Interpreter(program, options ?? new ScriptOptions(), _builtins, cancellationToken);
        return interpreter.Run();
    }

    public Task<ScriptResult> RunAsync(string source, ScriptOptions? options = null, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Run(source, options, cancellationToken), cancellationToken);
    }
}
