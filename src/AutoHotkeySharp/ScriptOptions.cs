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

    /// <summary>Optional host for script Gui windows and menus; when omitted, Gui.Show fails.</summary>
    public IScriptGuiHost? GuiHost { get; init; }

    /// <summary>Optional input host for Send/Click/MouseMove; defaults to Win32 SendInput.</summary>
    public IScriptInputHost? Input { get; init; }

    /// <summary>Command-line arguments exposed to scripts as the 1-based <c>A_Args</c> array.</summary>
    public IReadOnlyList<string> Args { get; init; } = [];
}
