using AHK.Parsing;

namespace AHK.Runtime;

internal sealed class ScriptFunction
{
    public ScriptFunction(
        string name,
        IReadOnlyList<Parameter> parameters,
        Stmt body,
        Scope? closure,
        bool isLambda)
    {
        Name = name;
        Parameters = parameters;
        Body = body;
        Closure = closure;
        IsLambda = isLambda;
    }

    public string Name { get; }

    public IReadOnlyList<Parameter> Parameters { get; }

    public Stmt Body { get; }

    public Scope? Closure { get; }

    public bool IsLambda { get; }
}
