using AHK;
using KeyDeck.Storage;

namespace KeyDeck.Scripts;

/// <summary>Adapts KeyDeck's BLite script data store to AutoHotkeySharp's <see cref="IScriptDataStore"/>.</summary>
public sealed class KeyDeckScriptDataStore : IScriptDataStore
{
    readonly ScriptDataStore _store;

    public KeyDeckScriptDataStore(KeyDeckDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _store = database.ScriptData;
    }

    public string? Read(string scriptId, string key) => _store.GetJson(scriptId, key);

    public void Write(string scriptId, string key, string jsonValue) => _store.SetJson(scriptId, key, jsonValue);

    public bool Delete(string scriptId, string key) => _store.Delete(scriptId, key);
}

/// <summary>Adapts KeyDeck's DPAPI-encrypted secret store to AutoHotkeySharp's <see cref="ISecretStore"/>.</summary>
public sealed class KeyDeckSecretStore : ISecretStore
{
    readonly SecretStore _store;

    public KeyDeckSecretStore(KeyDeckDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _store = database.Secrets;
    }

    public string? Read(string ownerType, string ownerId, string name) => _store.Read(ownerType, ownerId, name);

    public void Write(string ownerType, string ownerId, string name, string value) =>
        _store.Write(ownerType, ownerId, name, value);

    public bool Delete(string ownerType, string ownerId, string name) => _store.Delete(ownerType, ownerId, name);
}
