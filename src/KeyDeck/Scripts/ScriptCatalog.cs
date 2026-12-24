using System.Security.Cryptography;
using AHK;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;

namespace KeyDeck.Scripts;

/// <summary>
/// Discovers user scripts in <c>%LocalAppData%\KeyDeck\Scripts</c>, keeps their BLite metadata
/// (stable id across renames via content fingerprint) and exposes them to the unified search
/// as script entries next to applications and built-in features.
/// </summary>
public sealed class ScriptCatalog
{
    public const string ClearRecycleBinId = "builtin.clear-recycle-bin";
    public const string BuiltinClearRecycleBinName = "清理回收站";
    public const string BuiltinClearRecycleBinSource = "FileRecycleEmpty()";
    public const string ScriptSecretOwnerType = "script";

    const string DefaultUserScriptDescription = "用户脚本";
    const string BuiltinScriptFileName = "clear-recycle-bin.ahk";

    readonly KeyDeckDatabase _database;
    readonly FeatureRegistry _registry;
    readonly Func<ScriptRecord, CancellationToken, Task<ScriptResult>> _execute;

    public ScriptCatalog(
        KeyDeckDatabase database,
        FeatureRegistry registry,
        KeyDeckScriptRuntime runtime,
        string? userScriptsDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(runtime);
        _database = database;
        _registry = registry;
        UserScriptsDirectory = ResolveUserScriptsDirectory(database, userScriptsDirectory);
        _execute = (record, cancellationToken) =>
            runtime.RunAsync(record, UserScriptsDirectory, UserScriptsDirectory, cancellationToken);
    }

    public ScriptCatalog(
        KeyDeckDatabase database,
        FeatureRegistry registry,
        Func<ScriptRecord, CancellationToken, Task<ScriptResult>> execute,
        string? userScriptsDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(registry);
        _database = database;
        _registry = registry;
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        UserScriptsDirectory = ResolveUserScriptsDirectory(database, userScriptsDirectory);
    }

    public string UserScriptsDirectory { get; }

    public static string ResolveUserScriptsDirectory(KeyDeckDatabase database, string? userScriptsDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        return string.IsNullOrWhiteSpace(userScriptsDirectory)
            ? Path.Combine(database.DirectoryPath, "Scripts")
            : userScriptsDirectory;
    }

    /// <summary>
    /// Reconciles the built-in script and user script directory with BLite metadata and the
    /// feature registry. Keeps a script's id when its file is renamed; deleted files keep
    /// their metadata and ScriptData but are removed from search until the file returns.
    /// </summary>
    public void Refresh()
    {
        Directory.CreateDirectory(UserScriptsDirectory);
        EnsureBuiltinScript();

        List<ScriptRecord> records = _database.Scripts.List().ToList();
        var userRecords = new Dictionary<string, ScriptRecord>(StringComparer.Ordinal);
        var byFileName = new Dictionary<string, ScriptRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (ScriptRecord record in records)
        {
            if (record.IsBuiltin)
                continue;
            userRecords[record.Id] = record;
            if (!string.IsNullOrWhiteSpace(record.FileName))
                byFileName[record.FileName] = record;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal) { ClearRecycleBinId };
        foreach (string filePath in EnumerateUserScriptFiles())
        {
            string fileName = Path.GetFileName(filePath);
            byte[] bytes;
            string source;
            try
            {
                bytes = File.ReadAllBytes(filePath);
                source = File.ReadAllText(filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            string contentHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            string baseName = Path.GetFileNameWithoutExtension(fileName);

            ScriptRecord? record = null;
            if (byFileName.TryGetValue(fileName, out ScriptRecord? byName) && !seenIds.Contains(byName.Id))
                record = byName;
            else
            {
                record = userRecords.Values.FirstOrDefault(candidate =>
                    !seenIds.Contains(candidate.Id)
                    && string.Equals(candidate.ContentHash, contentHash, StringComparison.OrdinalIgnoreCase)
                    && !File.Exists(Path.Combine(UserScriptsDirectory, candidate.FileName)));
            }

            bool isNew = record is null;
            if (record is null)
            {
                record = new ScriptRecord
                {
                    Id = MakeUserId(contentHash, userRecords.Keys.Concat(seenIds)),
                    IsBuiltin = false,
                    Enabled = true,
                    CreatedAt = StorageTimestamps.NowMs(),
                };
            }

            string previousBaseName = string.IsNullOrWhiteSpace(record.FileName)
                ? string.Empty
                : Path.GetFileNameWithoutExtension(record.FileName);
            bool renamed = !string.Equals(record.FileName, fileName, StringComparison.OrdinalIgnoreCase);

            if (isNew || string.IsNullOrWhiteSpace(record.Name)
                || (renamed && string.Equals(record.Name, previousBaseName, StringComparison.OrdinalIgnoreCase)))
            {
                record.Name = baseName;
            }

            string derivedDescription = DeriveDescription(source);
            if (isNew || !string.IsNullOrWhiteSpace(derivedDescription))
                record.Description = string.IsNullOrWhiteSpace(derivedDescription)
                    ? DefaultUserScriptDescription
                    : derivedDescription;
            else if (string.IsNullOrWhiteSpace(record.Description))
                record.Description = DefaultUserScriptDescription;

            record.FileName = fileName;
            record.Source = source;
            record.ContentHash = contentHash;
            record.IsBuiltin = false;
            _database.Scripts.Save(record);
            userRecords[record.Id] = record;
            seenIds.Add(record.Id);
            RegisterScriptFeature(record, isBuiltin: false, baseName);
        }

        foreach (ScriptRecord stale in userRecords.Values)
        {
            if (!seenIds.Contains(stale.Id))
                _registry.RemoveFeature(stale.Id);
        }
    }

    public IReadOnlyList<ScriptRecord> ListScripts() =>
        _database.Scripts.List()
            .OrderByDescending(record => record.IsBuiltin)
            .ThenBy(record => record.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public ScriptRecord? GetScript(string scriptId)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        return _database.Scripts.Get(scriptId);
    }

    /// <summary>Runs the stored script source on a background thread through AutoHotkeySharp.</summary>
    public async Task<ScriptResult> ExecuteAsync(string scriptId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        if (!_registry.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId))
            throw new InvalidOperationException("脚本分组已关闭。");

        ScriptRecord? record = _database.Scripts.Get(scriptId);
        if (record is null)
            throw new InvalidOperationException($"脚本不存在：{scriptId}");
        if (!record.Enabled)
            throw new InvalidOperationException($"脚本已停用：{record.Name}");

        return await _execute(record, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes script metadata and removes the search entry. Script data is preserved by
    /// default; pass <paramref name="purgeData"/> or call <see cref="CleanupScriptData"/>
    /// to explicitly remove the retained data/secrets.
    /// </summary>
    public bool DeleteScript(string scriptId, bool purgeData = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        bool removed = _database.Scripts.Delete(scriptId);
        _registry.RemoveFeature(scriptId);
        if (purgeData)
            CleanupScriptData(scriptId);
        return removed;
    }

    /// <summary>Explicit clean-up entry for data and DPAPI secrets left behind by a deleted script.</summary>
    public int CleanupScriptData(string scriptId)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        int removed = _database.ScriptData.DeleteAll(scriptId);
        foreach (string name in _database.Secrets.ListNames(ScriptSecretOwnerType, scriptId))
            _database.Secrets.Delete(ScriptSecretOwnerType, scriptId, name);
        return removed;
    }

    void EnsureBuiltinScript()
    {
        ScriptRecord? existing = _database.Scripts.Get(ClearRecycleBinId);
        ScriptRecord record = existing ?? new ScriptRecord
        {
            Id = ClearRecycleBinId,
            Enabled = true,
            IsBuiltin = true,
            CreatedAt = StorageTimestamps.NowMs(),
        };
        record.Name = BuiltinClearRecycleBinName;
        record.Description = "清空系统回收站";
        record.FileName = BuiltinScriptFileName;
        record.Source = BuiltinClearRecycleBinSource;
        record.IsBuiltin = true;
        _database.Scripts.Save(record);
        RegisterScriptFeature(record, isBuiltin: true, ClearRecycleBinId);
    }

    void RegisterScriptFeature(ScriptRecord record, bool isBuiltin, string baseName)
    {
        string scriptId = record.Id;
        string displayName = string.IsNullOrWhiteSpace(record.Name) ? scriptId : record.Name;
        var keywords = new List<string> { displayName };
        if (!string.IsNullOrWhiteSpace(baseName))
            keywords.Add(baseName);
        if (isBuiltin)
        {
            keywords.AddRange(["清理回收站", "清空回收站", "回收站", "recycle", "recycle bin", "clear-recycle-bin"]);
        }
        else
        {
            keywords.Add("脚本");
        }

        _registry.UpsertFeature(new BuiltinFeature
        {
            Id = scriptId,
            GroupId = KeyDeckFeatures.ScriptsGroupId,
            Name = displayName,
            Description = record.Description,
            Keywords = keywords,
            Icon = displayName.Length > 0 ? displayName[..1] : "脚",
            SearchEntry = true,
            SearchKind = SearchResultKind.Script,
            Activate = context => ExecuteForRegistryAsync(scriptId, context.CancellationToken),
        });
    }

    async Task ExecuteForRegistryAsync(string scriptId, CancellationToken cancellationToken)
    {
        await ExecuteAsync(scriptId, cancellationToken).ConfigureAwait(false);
    }

    string[] EnumerateUserScriptFiles()
    {
        try
        {
            return Directory.EnumerateFiles(UserScriptsDirectory, "*.ahk", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    static string MakeUserId(string contentHash, IEnumerable<string> existingIds)
    {
        var used = new HashSet<string>(existingIds, StringComparer.Ordinal);
        string baseId = "user." + contentHash[..12];
        string candidate = baseId;
        int suffix = 2;
        while (!used.Add(candidate))
            candidate = $"{baseId}-{suffix++}";
        return candidate;
    }

    static string DeriveDescription(string source)
    {
        using var reader = new StringReader(source);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;
            if (trimmed.StartsWith(';'))
            {
                string text = trimmed[1..].Trim();
                if (text.Length > 0)
                    return text.Length <= 200 ? text : text[..200];
                continue;
            }
            break;
        }
        return string.Empty;
    }
}
