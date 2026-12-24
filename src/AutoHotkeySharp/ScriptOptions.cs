namespace AHK;

public sealed class ScriptOptions
{
    public string ScriptId { get; init; } = "adhoc";

    public string ScriptName { get; init; } = "script";

    public string ScriptDir { get; init; } = string.Empty;

    public string WorkingDir { get; init; } = string.Empty;

    public IScriptDataStore? Data { get; init; }

    public ISecretStore? Secrets { get; init; }

    public IScriptUiHost? Ui { get; init; }

    /// <summary>Optional input host for Send/Click/MouseMove; defaults to Win32 SendInput.</summary>
    public IScriptInputHost? Input { get; init; }
}
