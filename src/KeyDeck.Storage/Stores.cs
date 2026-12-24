using System.Security.Cryptography;
using System.Text;
using KeyDeck.Core.Features;
using KeyDeck.Storage.Records;

namespace KeyDeck.Storage;

/// <summary>App-level settings stored as JSON values keyed by setting id (AI config, etc.).</summary>
public sealed class AppSettingsStore
{
    readonly KeyDeckDatabase _database;

    internal AppSettingsStore(KeyDeckDatabase database) => _database = database;

    public string? Get(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return SyncWait.Get(_database.Context.AppSettings.FindByIdAsync(id))?.ValueJson;
    }

    public void Set(string id, string valueJson)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(valueJson);
        SyncWait.Get(_database.Context.AppSettings.UpsertAsync(new AppSettingRecord
        {
            Id = id,
            ValueJson = valueJson,
            UpdatedAt = StorageTimestamps.NowMs(),
        }));
    }

    public bool Delete(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return SyncWait.Get(_database.Context.AppSettings.DeleteAsync(id));
    }

    public IReadOnlyList<AppSettingRecord> List() =>
        SyncWait.ToList(_database.Context.AppSettings.FindAllAsync(CancellationToken.None));
}

/// <summary>Per-group feature switches (core / scripts / ai / ...).</summary>
public sealed class FeatureGroupStore : IFeatureGroupState
{
    readonly KeyDeckDatabase _database;

    internal FeatureGroupStore(KeyDeckDatabase database) => _database = database;

    public bool? GetEnabled(string groupId)
    {
        ArgumentException.ThrowIfNullOrEmpty(groupId);
        return SyncWait.Get(_database.Context.FeatureGroups.FindByIdAsync(groupId))?.Enabled;
    }

    public void SetEnabled(string groupId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrEmpty(groupId);
        SyncWait.Get(_database.Context.FeatureGroups.UpsertAsync(new FeatureGroupRecord
        {
            Id = groupId,
            Enabled = enabled,
            UpdatedAt = StorageTimestamps.NowMs(),
        }));
    }

    public bool Delete(string groupId)
    {
        ArgumentException.ThrowIfNullOrEmpty(groupId);
        return SyncWait.Get(_database.Context.FeatureGroups.DeleteAsync(groupId));
    }

    public IReadOnlyList<FeatureGroupRecord> List() =>
        SyncWait.ToList(_database.Context.FeatureGroups.FindAllAsync(CancellationToken.None));
}

/// <summary>Script metadata: builtin and user scripts share stable ids.</summary>
public sealed class ScriptStore
{
    readonly KeyDeckDatabase _database;

    internal ScriptStore(KeyDeckDatabase database) => _database = database;

    public ScriptRecord? Get(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return SyncWait.Get(_database.Context.Scripts.FindByIdAsync(id));
    }

    public void Save(ScriptRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentException.ThrowIfNullOrEmpty(record.Id);
        long now = StorageTimestamps.NowMs();
        if (record.CreatedAt <= 0) record.CreatedAt = now;
        record.UpdatedAt = now;
        SyncWait.Get(_database.Context.Scripts.UpsertAsync(record));
    }

    public bool Delete(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return SyncWait.Get(_database.Context.Scripts.DeleteAsync(id));
    }

    public IReadOnlyList<ScriptRecord> List() =>
        SyncWait.ToList(_database.Context.Scripts.FindAllAsync(CancellationToken.None));
}

/// <summary>Per-script JSON key/value data isolated by stable script id.</summary>
public sealed class ScriptDataStore
{
    readonly KeyDeckDatabase _database;

    internal ScriptDataStore(KeyDeckDatabase database) => _database = database;

    public string? GetJson(string scriptId, string key)
    {
        ArgumentNullException.ThrowIfNull(scriptId);
        ArgumentNullException.ThrowIfNull(key);
        string id = ScriptDataRecord.MakeId(scriptId, key);
        return SyncWait.Get(_database.Context.ScriptData.FindByIdAsync(id))?.ValueJson;
    }

    public void SetJson(string scriptId, string key, string valueJson)
    {
        ArgumentNullException.ThrowIfNull(scriptId);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(valueJson);
        SyncWait.Get(_database.Context.ScriptData.UpsertAsync(new ScriptDataRecord
        {
            Id = ScriptDataRecord.MakeId(scriptId, key),
            ScriptId = scriptId,
            Key = key,
            ValueJson = valueJson,
            UpdatedAt = StorageTimestamps.NowMs(),
        }));
    }

    public bool Delete(string scriptId, string key)
    {
        ArgumentNullException.ThrowIfNull(scriptId);
        ArgumentNullException.ThrowIfNull(key);
        string id = ScriptDataRecord.MakeId(scriptId, key);
        return SyncWait.Get(_database.Context.ScriptData.DeleteAsync(id));
    }

    public IReadOnlyList<ScriptDataRecord> List(string scriptId)
    {
        ArgumentNullException.ThrowIfNull(scriptId);
        return SyncWait.ToList(_database.Context.ScriptData.FindAllAsync(CancellationToken.None))
            .Where(record => string.Equals(record.ScriptId, scriptId, StringComparison.Ordinal))
            .ToList();
    }

    public int DeleteAll(string scriptId)
    {
        ArgumentNullException.ThrowIfNull(scriptId);
        var records = SyncWait.ToList(_database.Context.ScriptData.FindAllAsync(CancellationToken.None))
            .Where(record => string.Equals(record.ScriptId, scriptId, StringComparison.Ordinal))
            .ToList();
        int removed = 0;
        var collection = _database.Context.ScriptData;
        foreach (ScriptDataRecord record in records)
        {
            if (SyncWait.Get(collection.DeleteAsync(record.Id)))
                removed++;
        }

        return removed;
    }
}

/// <summary>DPAPI-encrypted secrets keyed by (owner type, owner id, name).</summary>
public sealed class SecretStore
{
    readonly KeyDeckDatabase _database;

    internal SecretStore(KeyDeckDatabase database) => _database = database;

    public void Write(string ownerType, string ownerId, string name, string plaintext)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerType);
        ArgumentException.ThrowIfNullOrEmpty(ownerId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(plaintext);

        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] protectedBlob;
        try
        {
            protectedBlob = DpapiProtector.Protect(plainBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }

        SyncWait.Get(_database.Context.Secrets.UpsertAsync(new SecretRecord
        {
            Id = SecretRecord.MakeId(ownerType, ownerId, name),
            OwnerType = ownerType,
            OwnerId = ownerId,
            Name = name,
            ProtectedBlob = protectedBlob,
            UpdatedAt = StorageTimestamps.NowMs(),
        }));
    }

    public string? Read(string ownerType, string ownerId, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerType);
        ArgumentException.ThrowIfNullOrEmpty(ownerId);
        ArgumentException.ThrowIfNullOrEmpty(name);

        SecretRecord? record = SyncWait.Get(_database.Context.Secrets.FindByIdAsync(
            SecretRecord.MakeId(ownerType, ownerId, name)));
        if (record is null) return null;

        byte[] plainBytes = DpapiProtector.Unprotect(record.ProtectedBlob);
        try
        {
            return Encoding.UTF8.GetString(plainBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    public bool Exists(string ownerType, string ownerId, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerType);
        ArgumentException.ThrowIfNullOrEmpty(ownerId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return SyncWait.Get(_database.Context.Secrets.FindByIdAsync(
            SecretRecord.MakeId(ownerType, ownerId, name))) is not null;
    }

    public bool Delete(string ownerType, string ownerId, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerType);
        ArgumentException.ThrowIfNullOrEmpty(ownerId);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return SyncWait.Get(_database.Context.Secrets.DeleteAsync(
            SecretRecord.MakeId(ownerType, ownerId, name)));
    }

    public IReadOnlyList<string> ListNames(string ownerType, string ownerId)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerType);
        ArgumentException.ThrowIfNullOrEmpty(ownerId);
        return SyncWait.ToList(_database.Context.Secrets.FindAllAsync(CancellationToken.None))
            .Where(record => string.Equals(record.OwnerType, ownerType, StringComparison.Ordinal)
                && string.Equals(record.OwnerId, ownerId, StringComparison.Ordinal))
            .OrderBy(record => record.Name, StringComparer.Ordinal)
            .Select(record => record.Name)
            .ToList();
    }
}
