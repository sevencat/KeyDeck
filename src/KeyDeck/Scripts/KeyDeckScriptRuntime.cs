using AHK;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;

namespace KeyDeck.Scripts;

/// <summary>
/// Binds AutoHotkeySharp's <see cref="ScriptOptions"/> to KeyDeck's script stores and
/// AwAUI interaction host so scripts run with persistent data/secrets and dialogs.
/// </summary>
public sealed class KeyDeckScriptRuntime
{
    readonly KeyDeckScriptDataStore _data;
    readonly KeyDeckSecretStore _secrets;
    readonly IScriptUiHost? _ui;
    readonly IScriptInputHost? _input;

    public KeyDeckScriptRuntime(KeyDeckDatabase database, IScriptUiHost? ui = null, IScriptInputHost? input = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        _data = new KeyDeckScriptDataStore(database);
        _secrets = new KeyDeckSecretStore(database);
        _ui = ui;
        _input = input;
        Engine = new ScriptEngine();
    }

    public ScriptEngine Engine { get; }

    public ScriptValidationResult Validate(string source) => Engine.Validate(source);

    public ScriptOptions CreateOptions(
        string scriptId,
        string? scriptName = null,
        string? scriptDir = null,
        string? workingDir = null,
        IReadOnlyList<string>? args = null)
    {
        string id = string.IsNullOrWhiteSpace(scriptId) ? "adhoc" : scriptId.Trim();
        return new ScriptOptions
        {
            ScriptId = id,
            ScriptName = string.IsNullOrWhiteSpace(scriptName) ? id : scriptName,
            ScriptDir = scriptDir ?? string.Empty,
            WorkingDir = workingDir ?? string.Empty,
            Data = _data,
            Secrets = _secrets,
            Ui = _ui,
            GuiHost = _ui as IScriptGuiHost,
            Input = _input,
            Args = args ?? [],
        };
    }

    public ScriptOptions CreateOptions(
        ScriptRecord script,
        string? scriptDir = null,
        string? workingDir = null,
        IReadOnlyList<string>? args = null)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (string.IsNullOrWhiteSpace(script.Id))
            throw new ArgumentException("Script id cannot be empty.", nameof(script));
        string name = !string.IsNullOrWhiteSpace(script.Name)
            ? script.Name
            : !string.IsNullOrWhiteSpace(script.FileName)
                ? script.FileName
                : script.Id;
        return CreateOptions(script.Id, name, scriptDir, workingDir, args);
    }

    public ScriptResult Run(string source, ScriptOptions? options = null, CancellationToken cancellationToken = default) =>
        Engine.Run(source, options ?? CreateOptions("adhoc"), cancellationToken);

    public Task<ScriptResult> RunAsync(string source, ScriptOptions? options = null, CancellationToken cancellationToken = default) =>
        Engine.RunAsync(source, options ?? CreateOptions("adhoc"), cancellationToken);

    public Task<ScriptResult> RunAsync(ScriptRecord script, CancellationToken cancellationToken = default) =>
        Engine.RunAsync(script.Source, CreateOptions(script), cancellationToken);

    public Task<ScriptResult> RunAsync(
        ScriptRecord script,
        string? scriptDir,
        string? workingDir = null,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? args = null) =>
        Engine.RunAsync(script.Source, CreateOptions(script, scriptDir, workingDir, args), cancellationToken);
}
