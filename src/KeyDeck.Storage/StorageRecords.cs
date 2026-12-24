using System.Text;

namespace KeyDeck.Storage.Records;

/// <summary>Composite primary key helper: length-prefixed parts cannot collide.</summary>
public static class RecordKeys
{
    public static string Compose(params string[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var builder = new StringBuilder();
        foreach (string part in parts)
        {
            string value = part ?? string.Empty;
            builder.Append(value.Length).Append(':').Append(value);
        }
        return builder.ToString();
    }
}

public static class StorageTimestamps
{
    public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

public sealed class ConfigRecord
{
    public string Id { get; set; } = string.Empty;

    public string PayloadJson { get; set; } = string.Empty;

    public long UpdatedAt { get; set; }
}

public sealed class AppSettingRecord
{
    public string Id { get; set; } = string.Empty;

    public string ValueJson { get; set; } = string.Empty;

    public long UpdatedAt { get; set; }
}

public sealed class FeatureGroupRecord
{
    public string Id { get; set; } = string.Empty;

    public bool Enabled { get; set; }

    public long UpdatedAt { get; set; }
}

public sealed class ScriptRecord
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    /// <summary>SHA-256 hex of the last discovered user script content, used to keep the id across file renames.</summary>
    public string ContentHash { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public bool IsBuiltin { get; set; }

    public long CreatedAt { get; set; }

    public long UpdatedAt { get; set; }
}

public sealed class ScriptDataRecord
{
    public string Id { get; set; } = string.Empty;

    public string ScriptId { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string ValueJson { get; set; } = "null";

    public long UpdatedAt { get; set; }

    public static string MakeId(string scriptId, string key) => RecordKeys.Compose(scriptId, key);
}

public sealed class SecretRecord
{
    public string Id { get; set; } = string.Empty;

    public string OwnerType { get; set; } = string.Empty;

    public string OwnerId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public byte[] ProtectedBlob { get; set; } = [];

    public long UpdatedAt { get; set; }

    public static string MakeId(string ownerType, string ownerId, string name) =>
        RecordKeys.Compose(ownerType, ownerId, name);
}

public sealed class AiSessionRecord
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public long CreatedAt { get; set; }

    public long UpdatedAt { get; set; }
}

public sealed class AiMessageRecord
{
    public string Id { get; set; } = string.Empty;

    public string SessionId { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public long CreatedAt { get; set; }
}
