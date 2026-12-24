using System.Text;
using System.Text.Json;

namespace KeyDeck.Core.Configuration;

public sealed class ConfigStore
{
    static readonly Encoding s_utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    readonly object _sync = new();

    public ConfigStore(string? configDirectory = null)
    {
        DirectoryPath = string.IsNullOrWhiteSpace(configDirectory) ? DefaultDirectory : configDirectory;
        FilePath = Path.Combine(DirectoryPath, "panels.json");
    }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeyDeck");

    public string DirectoryPath { get; }

    public string FilePath { get; }

    public bool Exists => File.Exists(FilePath);

    public AppConfig Load()
    {
        lock (_sync)
        {
            if (!File.Exists(FilePath)) return new AppConfig();

            try
            {
                string json = File.ReadAllText(FilePath, s_utf8NoBom);
                AppConfig config = JsonSerializer.Deserialize(json, KeyDeckJsonContext.Default.AppConfig) ?? new AppConfig();
                config.Normalize();
                return config;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return new AppConfig();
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
            Directory.CreateDirectory(DirectoryPath);
            string tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, json, s_utf8NoBom);
            File.Move(tempPath, FilePath, overwrite: true);
        }
    }
}
