namespace AHK.Runtime;

internal sealed class Scope
{
    readonly Dictionary<string, object?> _variables = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _globalNames = new(StringComparer.OrdinalIgnoreCase);

    public Scope(Scope? parent, bool isFunctionBoundary)
    {
        Parent = parent;
        IsFunctionBoundary = isFunctionBoundary;
    }

    public Scope? Parent { get; }

    public bool IsFunctionBoundary { get; }

    public Scope GlobalScope
    {
        get
        {
            Scope scope = this;
            while (scope.Parent is not null)
                scope = scope.Parent;
            return scope;
        }
    }

    public void SetLocal(string name, object? value) => _variables[name] = value;

    public bool TryGetLocal(string name, out object? value) => _variables.TryGetValue(name, out value);

    public void DeclareGlobal(string name) => _globalNames.Add(name);

    public bool TryGet(string name, out object? value)
    {
        Scope? scope = this;
        while (scope is not null)
        {
            if (scope._variables.TryGetValue(name, out value))
                return true;

            if (scope.Parent is null)
                return false;

            if (scope.IsFunctionBoundary && !scope._globalNames.Contains(name))
                return false;

            scope = scope.Parent;
        }

        value = null;
        return false;
    }

    public void Assign(string name, object? value)
    {
        Scope? scope = this;
        while (scope is not null)
        {
            if (scope._variables.ContainsKey(name))
            {
                scope._variables[name] = value;
                return;
            }

            if (scope._globalNames.Contains(name))
            {
                scope.GlobalScope._variables[name] = value;
                return;
            }

            if (scope.IsFunctionBoundary)
                break;

            scope = scope.Parent;
        }

        _variables[name] = value;
    }

    public void AssignGlobal(string name, object? value) => GlobalScope._variables[name] = value;
}
