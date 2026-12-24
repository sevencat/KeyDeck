using AHK;
using KeyDeck.Storage.Records;

namespace KeyDeck.Scripts;

/// <summary>
/// Editing facade over <see cref="ScriptCatalog"/>: validates AutoHotkeySharp syntax before
/// creating, updating or deleting user scripts from the script manager UI.
/// </summary>
public sealed class ScriptManager
{
    readonly ScriptCatalog _catalog;
    readonly KeyDeckScriptRuntime _runtime;

    public ScriptManager(ScriptCatalog catalog, KeyDeckScriptRuntime runtime)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    }

    public string ScriptsDirectory => _catalog.UserScriptsDirectory;

    public IReadOnlyList<ScriptRecord> ListScripts() => _catalog.ListScripts();

    public IReadOnlyList<ScriptRecord> Refresh()
    {
        _catalog.Refresh();
        return _catalog.ListScripts();
    }

    public ScriptRecord Save(string? scriptId, string fileName, string source)
    {
        string text = source ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("请输入脚本内容。");
        ScriptValidationResult validation = _runtime.Validate(text);
        if (!validation.IsValid)
        {
            ScriptDiagnostic diagnostic = validation.Diagnostics[0];
            throw new InvalidDataException($"语法错误（第 {diagnostic.Line} 行第 {diagnostic.Column} 列）：{diagnostic.Message}");
        }
        return _catalog.SaveUserScript(scriptId, fileName, text);
    }

    public bool Delete(string scriptId) => _catalog.DeleteUserScript(scriptId);
}
