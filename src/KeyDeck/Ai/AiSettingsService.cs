using System.Security.Cryptography;
using System.Text.Json;
using KeyDeck.Core.Ai;
using KeyDeck.Storage;

namespace KeyDeck.Ai;

/// <summary>Storage identifiers for AI settings (non-secret options in AppSettings, API key in DPAPI Secrets).</summary>
public static class AiStorageKeys
{
    public const string OptionsId = "ai.options";
    public const string SecretOwnerType = "ai";
    public const string SecretOwnerId = "default";
    public const string ApiKeyName = "apiKey";
}

public sealed record AiConfigSnapshot(AiOptions Options, string? ApiKey)
{
    public bool IsConfigured => Options.IsConfigured && !string.IsNullOrWhiteSpace(ApiKey);
}

/// <summary>Reads and writes AI options and the encrypted API key.</summary>
public sealed class AiSettingsService
{
    readonly AppSettingsStore _settings;
    readonly SecretStore _secrets;

    public AiSettingsService(AppSettingsStore settings, SecretStore secrets)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
    }

    public AiConfigSnapshot Load() => new(LoadOptions(), LoadApiKey());

    public AiOptions LoadOptions()
    {
        string? json = _settings.Get(AiStorageKeys.OptionsId);
        if (string.IsNullOrWhiteSpace(json))
            return new AiOptions().Normalize();
        try
        {
            AiOptions? parsed = JsonSerializer.Deserialize(json, AiJsonContext.Default.AiOptions);
            return (parsed ?? new AiOptions()).Normalize();
        }
        catch (JsonException)
        {
            return new AiOptions().Normalize();
        }
    }

    public string? LoadApiKey()
    {
        try
        {
            return _secrets.Read(AiStorageKeys.SecretOwnerType, AiStorageKeys.SecretOwnerId, AiStorageKeys.ApiKeyName);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void Save(AiOptions options, string? apiKey)
    {
        ArgumentNullException.ThrowIfNull(options);
        AiOptions normalized = options.Normalize();
        _settings.Set(AiStorageKeys.OptionsId, JsonSerializer.Serialize(normalized, AiJsonContext.Default.AiOptions));
        string key = (apiKey ?? string.Empty).Trim();
        if (key.Length == 0)
            _secrets.Delete(AiStorageKeys.SecretOwnerType, AiStorageKeys.SecretOwnerId, AiStorageKeys.ApiKeyName);
        else
            _secrets.Write(AiStorageKeys.SecretOwnerType, AiStorageKeys.SecretOwnerId, AiStorageKeys.ApiKeyName, key);
    }
}
