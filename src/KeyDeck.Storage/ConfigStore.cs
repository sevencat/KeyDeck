using System.Diagnostics;
using System.Text;
using System.Text.Json;
using KeyDeck.Core.Configuration;
using KeyDeck.Storage.Records;

namespace KeyDeck.Storage;

/// <summary>
/// BLite-backed configuration store. The whole <see cref="AppConfig"/> lives in the single
/// Config/main record; legacy panels.json is read once for migration and renamed to .bak.
/// </summary>
public sealed class ConfigStore : IConfigStore, IDisposable
{
    internal const string ConfigRecordId = "main";
    static readonly Encoding s_utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    readonly KeyDeckDatabase _database;
    readonly bool _ownsDatabase;
    readonly Action<string>? _log;
    readonly object _sync = new();
    bool _disposed;

    public ConfigStore(string? configDirectory = null)
        : this(new KeyDeckDatabase(configDirectory), ownsDatabase: true, log: null)
    {
    }

    public ConfigStore(KeyDeckDatabase database, Action<string>? log = null)
        : this(database, ownsDatabase: false, log)
    {
    }

    ConfigStore(KeyDeckDatabase database, bool ownsDatabase, Action<string>? log)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _ownsDatabase = ownsDatabase;
        _log = log;
    }

    public string DirectoryPath => _database.DirectoryPath;

    public string DatabasePath => _database.DatabasePath;

    public string LegacyFilePath => _database.LegacyConfigPath;

    public KeyDeckDatabase Database => _database;

    public bool Exists
    {
        get
        {
            lock (_sync)
            {
                try
                {
                    return SyncWait.Get(_database.Context.Config.FindByIdAsync(ConfigRecordId)) is not null;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Log("检查配置是否存在失败", ex);
                    return false;
                }
            }
        }
    }

    public AppConfig Load()
    {
        lock (_sync)
        {
            try
            {
                return LoadCore();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Log("读取配置存储失败，回退默认配置", ex);
                return RecoverWithDefault();
            }
        }
    }

    public string Serialize(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return JsonSerializer.Serialize(config, KeyDeckJsonContext.Default.AppConfig);
    }

    public void Save(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        SaveJson(Serialize(config));
    }

    public void SaveJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        lock (_sync)
        {
            SaveJsonCore(_database.Context, json);
        }
    }

    AppConfig LoadCore()
    {
        KeyDeckDbContext context = _database.Context;
        ConfigRecord? record = SyncWait.Get(context.Config.FindByIdAsync(ConfigRecordId));
        if (record is not null)
        {
            if (TryDeserialize(record.PayloadJson, out AppConfig? config))
                return config;

            Log("Config/main 内容损坏，已恢复默认配置", null);
            return WriteDefault(context);
        }

        if (TryMigrateLegacy(context, out AppConfig? migrated))
            return migrated;

        return WriteDefault(context);
    }

    bool TryDeserialize(string? json, out AppConfig config)
    {
        config = null!;
        if (string.IsNullOrWhiteSpace(json)) return false;

        try
        {
            AppConfig? parsed = JsonSerializer.Deserialize(json, KeyDeckJsonContext.Default.AppConfig);
            if (parsed is null) return false;
            parsed.Normalize();
            config = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    bool TryMigrateLegacy(KeyDeckDbContext context, out AppConfig config)
    {
        config = null!;
        string legacyPath = _database.LegacyConfigPath;
        if (!File.Exists(legacyPath)) return false;

        string json;
        try
        {
            json = File.ReadAllText(legacyPath, s_utf8NoBom);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log("读取旧 panels.json 失败，忽略迁移", ex);
            return false;
        }

        if (!TryDeserialize(json, out AppConfig migrated))
        {
            Log("旧 panels.json 解析失败，忽略迁移", null);
            return false;
        }

        SaveJsonCore(context, Serialize(migrated));

        try
        {
            File.Move(legacyPath, legacyPath + ".bak", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log("旧 panels.json 迁移后重命名为 .bak 失败", ex);
        }

        config = migrated;
        return true;
    }

    AppConfig WriteDefault(KeyDeckDbContext context)
    {
        var config = new AppConfig();
        config.Normalize();
        SaveJsonCore(context, Serialize(config));
        return config;
    }

    static void SaveJsonCore(KeyDeckDbContext context, string json)
    {
        SyncWait.Get(context.Config.UpsertAsync(new ConfigRecord
        {
            Id = ConfigRecordId,
            PayloadJson = json,
            UpdatedAt = StorageTimestamps.NowMs(),
        }));
    }

    AppConfig RecoverWithDefault()
    {
        try
        {
            _database.ResetAfterCorruption();
            return LoadCore();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log("重建配置存储失败，仅使用内存默认配置", ex);
            return new AppConfig();
        }
    }

    void Log(string message, Exception? exception)
    {
        string line = exception is null
            ? $"KeyDeck: {message}."
            : $"KeyDeck: {message}: {exception.GetType().Name}: {exception.Message}";
        if (_log is not null)
            _log(line);
        else
            Trace.TraceWarning(line);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }

        if (_ownsDatabase)
            _database.Dispose();
    }
}
