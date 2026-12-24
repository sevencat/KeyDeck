namespace AHK;

public sealed class ScriptDiagnostic
{
    public string Message { get; }

    public int Line { get; }

    public int Column { get; }

    public ScriptDiagnostic(string message, int line, int column)
    {
        Message = message;
        Line = line;
        Column = column;
    }
}

public sealed class ScriptValidationResult
{
    public bool IsValid { get; }

    public IReadOnlyList<ScriptDiagnostic> Diagnostics { get; }

    ScriptValidationResult(bool isValid, IReadOnlyList<ScriptDiagnostic> diagnostics)
    {
        IsValid = isValid;
        Diagnostics = diagnostics;
    }

    public static ScriptValidationResult Valid() => new(true, []);

    public static ScriptValidationResult Invalid(string message, int line, int column) =>
        new(false, [new ScriptDiagnostic(message, line, column)]);
}
