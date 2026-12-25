using System.Security.Cryptography;
using System.Text;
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

    public const int MaxUserScriptLength = 512 * 1024;

    static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    static readonly HashSet<string> ReservedFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    readonly KeyDeckDatabase _database;
    readonly FeatureRegistry _registry;
    readonly Func<ScriptRecord, IReadOnlyList<string>, CancellationToken, Task<ScriptResult>> _execute;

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
        _execute = (record, args, cancellationToken) =>
            runtime.RunAsync(record, UserScriptsDirectory, UserScriptsDirectory, cancellationToken, args);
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
        ArgumentNullException.ThrowIfNull(execute);
        _execute = (record, _, cancellationToken) => execute(record, cancellationToken);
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
    public Task<ScriptResult> ExecuteAsync(string scriptId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(scriptId, arguments: null, cancellationToken);

    /// <summary>
    /// Runs the stored script with command-line arguments exposed as <c>A_Args</c>
    /// (e.g. launcher query <c>gs 测试</c> passes "测试").
    /// </summary>
    public async Task<ScriptResult> ExecuteAsync(
        string scriptId,
        IReadOnlyList<string>? arguments,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        if (!_registry.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId))
            throw new InvalidOperationException("脚本分组已关闭。");

        ScriptRecord? record = _database.Scripts.Get(scriptId);
        if (record is null)
            throw new InvalidOperationException($"脚本不存在：{scriptId}");
        if (!record.Enabled)
            throw new InvalidOperationException($"脚本已停用：{record.Name}");

        return await _execute(record, arguments ?? [], cancellationToken).ConfigureAwait(false);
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

    /// <summary>
    /// Creates a new user script file or updates an existing one (optionally renaming it) and
    /// keeps its id, script data and BLite metadata stable. Writes UTF-8 (no BOM) into the
    /// user scripts directory and refreshes its search entry immediately.
    /// </summary>
    public ScriptRecord SaveUserScript(string? scriptId, string fileName, string source)
    {
        string normalizedFileName = NormalizeScriptFileName(fileName);
        string text = source ?? string.Empty;
        if (text.Length > MaxUserScriptLength)
            throw new ArgumentException($"脚本内容过长（最多 {MaxUserScriptLength / 1024} KB）。");

        ScriptRecord? existing = null;
        if (!string.IsNullOrWhiteSpace(scriptId))
        {
            existing = _database.Scripts.Get(scriptId)
                ?? throw new InvalidOperationException($"脚本不存在：{scriptId}");
            if (existing.IsBuiltin)
                throw new InvalidOperationException("内置脚本不可编辑。");
        }

        List<ScriptRecord> records = _database.Scripts.List().ToList();
        foreach (ScriptRecord record in records)
        {
            if (record.IsBuiltin)
                continue;
            if (existing is not null && string.Equals(record.Id, existing.Id, StringComparison.Ordinal))
                continue;
            if (string.Equals(record.FileName, normalizedFileName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"同名脚本已存在：{normalizedFileName}");
        }

        Directory.CreateDirectory(UserScriptsDirectory);
        string newPath = Path.Combine(UserScriptsDirectory, normalizedFileName);
        string fullNewPath = Path.GetFullPath(newPath);
        string? oldPath = existing is not null
            && !string.IsNullOrWhiteSpace(existing.FileName)
            && !string.Equals(existing.FileName, normalizedFileName, StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(UserScriptsDirectory, existing.FileName)
                : null;
        string? fullOldPath = oldPath is null ? null : Path.GetFullPath(oldPath);
        bool samePhysicalFile = fullOldPath is not null
            && string.Equals(fullOldPath, fullNewPath, StringComparison.OrdinalIgnoreCase);
        bool overwritesKnownFile = existing is not null
            && !string.IsNullOrWhiteSpace(existing.FileName)
            && string.Equals(
                Path.GetFullPath(Path.Combine(UserScriptsDirectory, existing.FileName)),
                fullNewPath,
                StringComparison.OrdinalIgnoreCase);
        if (File.Exists(newPath) && !overwritesKnownFile)
            throw new InvalidOperationException($"脚本文件已存在：{normalizedFileName}，请更换文件名或先重新扫描。");

        File.WriteAllText(newPath, text, Utf8NoBom);
        if (fullOldPath is not null && !samePhysicalFile && File.Exists(oldPath!))
            File.Delete(oldPath!);

        byte[] bytes = Utf8NoBom.GetBytes(text);
        string contentHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        string baseName = Path.GetFileNameWithoutExtension(normalizedFileName);
        string derivedDescription = DeriveDescription(text);
        string description = string.IsNullOrWhiteSpace(derivedDescription)
            ? DefaultUserScriptDescription
            : derivedDescription;
        long now = StorageTimestamps.NowMs();

        ScriptRecord saved;
        if (existing is null)
        {
            saved = new ScriptRecord
            {
                Id = MakeUserId(contentHash, records.Select(record => record.Id)),
                Name = baseName,
                Description = description,
                FileName = normalizedFileName,
                Source = text,
                ContentHash = contentHash,
                Enabled = true,
                IsBuiltin = false,
                CreatedAt = now,
                UpdatedAt = now,
            };
        }
        else
        {
            saved = existing;
            string previousBaseName = string.IsNullOrWhiteSpace(existing.FileName)
                ? string.Empty
                : Path.GetFileNameWithoutExtension(existing.FileName);
            bool renamed = !string.Equals(existing.FileName, normalizedFileName, StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(existing.Name)
                || (renamed && string.Equals(existing.Name, previousBaseName, StringComparison.OrdinalIgnoreCase)))
            {
                saved.Name = baseName;
            }
            saved.Description = description;
            saved.FileName = normalizedFileName;
            saved.Source = text;
            saved.ContentHash = contentHash;
            saved.Enabled = true;
            saved.IsBuiltin = false;
            saved.UpdatedAt = now;
        }

        _database.Scripts.Save(saved);
        RegisterScriptFeature(saved, isBuiltin: false, baseName);
        return saved;
    }

    /// <summary>
    /// Deletes a user script file, its metadata and search entry. Script data and secrets are
    /// preserved, matching <see cref="DeleteScript"/>.
    /// </summary>
    public bool DeleteUserScript(string scriptId)
    {
        ArgumentException.ThrowIfNullOrEmpty(scriptId);
        ScriptRecord? record = _database.Scripts.Get(scriptId);
        if (record is null)
            return false;
        if (record.IsBuiltin)
            throw new InvalidOperationException("内置脚本不可删除。");
        if (!string.IsNullOrWhiteSpace(record.FileName))
        {
            string path = Path.Combine(UserScriptsDirectory, record.FileName);
            if (File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new IOException($"无法删除脚本文件：{ex.Message}", ex);
                }
            }
        }
        return DeleteScript(scriptId);
    }

    static string NormalizeScriptFileName(string fileName)
    {
        string name = (fileName ?? string.Empty).Trim();
        if (name.Length == 0)
            throw new ArgumentException("请输入脚本文件名。");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains('/') || name.Contains('\\'))
            throw new ArgumentException("脚本文件名包含非法字符。");
        if (!name.EndsWith(".ahk", StringComparison.OrdinalIgnoreCase))
            name += ".ahk";
        if (name.Length > 120)
            throw new ArgumentException("脚本文件名过长（最多 120 个字符）。");
        string stem = Path.GetFileNameWithoutExtension(name);
        if (string.IsNullOrWhiteSpace(stem))
            throw new ArgumentException("请输入脚本文件名。");
        if (ReservedFileNames.Contains(stem))
            throw new ArgumentException("脚本文件名不能使用系统保留名称。");
        return name;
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
            Activate = context => ExecuteForRegistryAsync(scriptId, context.Arguments, context.CancellationToken),
        });
    }

    async Task ExecuteForRegistryAsync(string scriptId, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        await ExecuteAsync(scriptId, arguments, cancellationToken).ConfigureAwait(false);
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
