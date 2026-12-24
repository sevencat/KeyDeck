namespace AHK;

public sealed class ScriptResult
{
    public int ExitCode { get; }

    public object? ReturnValue { get; }

    public TimeSpan Elapsed { get; }

    public ScriptResult(int exitCode, object? returnValue, TimeSpan elapsed)
    {
        ExitCode = exitCode;
        ReturnValue = returnValue;
        Elapsed = elapsed;
    }
}
