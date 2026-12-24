namespace KeyDeck.Core.Configuration;

/// <summary>Configuration persistence boundary used by <see cref="DebouncedConfigSaver"/> and the app shell.</summary>
public interface IConfigStore
{
    bool Exists { get; }

    AppConfig Load();

    string Serialize(AppConfig config);

    void Save(AppConfig config);

    void SaveJson(string json);
}
