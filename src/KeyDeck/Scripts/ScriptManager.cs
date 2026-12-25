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
        ValidateOrThrow(text);
        return _catalog.SaveUserScript(scriptId, fileName, text);
    }

    public bool Delete(string scriptId) => _catalog.DeleteUserScript(scriptId);

    /// <summary>
    /// Renames a user script file without touching its saved content: keeps the script id,
    /// script data/secrets and BLite metadata stable, and refreshes the search entry.
    /// </summary>
    public ScriptRecord Rename(string scriptId, string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        ScriptRecord record = _catalog.GetScript(scriptId)
            ?? throw new InvalidOperationException($"脚本不存在：{scriptId}");
        if (record.IsBuiltin)
            throw new InvalidOperationException("内置脚本不可重命名。");
        return _catalog.SaveUserScript(scriptId, fileName, record.Source);
    }

    /// <summary>
    /// Validates and executes editor source directly (without saving) on a background thread;
    /// <paramref name="arguments"/> are exposed to the script as <c>A_Args</c>.
    /// </summary>
    public Task<ScriptResult> ExecuteAsync(
        string source,
        IReadOnlyList<string>? arguments = null,
        CancellationToken cancellationToken = default)
    {
        string text = source ?? string.Empty;
        ValidateOrThrow(text);
        ScriptOptions options = _runtime.CreateOptions(
            "adhoc",
            "editor",
            _catalog.UserScriptsDirectory,
            _catalog.UserScriptsDirectory,
            arguments);
        return _runtime.RunAsync(text, options, cancellationToken);
    }

    void ValidateOrThrow(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("请输入脚本内容。");
        ScriptValidationResult validation = _runtime.Validate(text);
        if (!validation.IsValid)
        {
            ScriptDiagnostic diagnostic = validation.Diagnostics[0];
            throw new InvalidDataException($"语法错误（第 {diagnostic.Line} 行第 {diagnostic.Column} 列）：{diagnostic.Message}");
        }
    }
}
