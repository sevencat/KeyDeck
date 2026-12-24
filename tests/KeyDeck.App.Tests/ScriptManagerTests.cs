using System.Text;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class ScriptManagerTests : IDisposable
{
    readonly string _databaseDirectory =
        Path.Combine(Path.GetTempPath(), "KeyDeckScriptManagerTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_databaseDirectory))
                Directory.Delete(_databaseDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    static (KeyDeckDatabase Database, FeatureRegistry Registry, ScriptCatalog Catalog, ScriptManager Manager) Create(KeyDeckDatabase database)
    {
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        var runtime = new KeyDeckScriptRuntime(database);
        var catalog = new ScriptCatalog(database, registry, runtime);
        catalog.Refresh();
        return (database, registry, catalog, new ScriptManager(catalog, runtime));
    }

    [Fact]
    public async Task Save_CreatesUserScriptFileMetadataSearchEntryAndValidatesInput()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        (_, FeatureRegistry registry, ScriptCatalog catalog, ScriptManager manager) = Create(database);

        Assert.Throws<ArgumentException>(() => manager.Save(null, "empty", "   "));
        Assert.Throws<InvalidDataException>(() => manager.Save(null, "bad", "if ("));
        Assert.False(File.Exists(Path.Combine(manager.ScriptsDirectory, "bad.ahk")));
        Assert.False(File.Exists(Path.Combine(manager.ScriptsDirectory, "empty.ahk")));

        ScriptRecord created = manager.Save(null, "hello", "; 新脚本\nreturn \"hi\"");

        Assert.StartsWith("user.", created.Id);
        Assert.Equal("hello", created.Name);
        Assert.Equal("新脚本", created.Description);
        Assert.Equal("hello.ahk", created.FileName);
        Assert.False(created.IsBuiltin);
        Assert.True(created.Enabled);

        string path = Path.Combine(manager.ScriptsDirectory, "hello.ahk");
        Assert.True(File.Exists(path));
        Assert.Equal("; 新脚本\nreturn \"hi\"", File.ReadAllText(path));
        byte[] raw = File.ReadAllBytes(path);
        Assert.False(raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF);

        SearchResultItem hit = Assert.Single(UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "hello",
            registry.GetGroupName));
        Assert.Equal(SearchResultKind.Script, hit.Kind);
        Assert.Equal("脚本", hit.Badge);
        Assert.Equal(created.Id, hit.ItemId);
        Assert.Equal("脚本 · 新脚本", hit.Subtitle);

        AHK.ScriptResult result = await catalog.ExecuteAsync(created.Id);
        Assert.Equal("hi", Convert.ToString(result.ReturnValue));
    }

    [Fact]
    public async Task Save_EditAndRenameKeepIdFileDataAndUpdateMetadata()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        (_, FeatureRegistry registry, ScriptCatalog catalog, ScriptManager manager) = Create(database);

        ScriptRecord created = manager.Save(null, "hello", "; 旧说明\nreturn DataRead(\"marker\", \"none\")");
        database.ScriptData.SetJson(created.Id, "marker", "\"kept\"");

        ScriptRecord edited = manager.Save(created.Id, "hello.ahk", "; 新说明\nreturn DataRead(\"marker\", \"none\")");

        Assert.Equal(created.Id, edited.Id);
        Assert.Equal("hello.ahk", edited.FileName);
        Assert.Equal("新说明", edited.Description);
        Assert.Equal("kept", Convert.ToString((await catalog.ExecuteAsync(created.Id)).ReturnValue));

        ScriptRecord renamed = manager.Save(created.Id, "renamed", "; 改名\nreturn \"changed\"");

        Assert.Equal(created.Id, renamed.Id);
        Assert.Equal("renamed", renamed.Name);
        Assert.Equal("renamed.ahk", renamed.FileName);
        Assert.Equal("改名", renamed.Description);
        Assert.False(File.Exists(Path.Combine(manager.ScriptsDirectory, "hello.ahk")));
        Assert.True(File.Exists(Path.Combine(manager.ScriptsDirectory, "renamed.ahk")));
        Assert.Equal("\"kept\"", database.ScriptData.GetJson(created.Id, "marker"));
        Assert.Equal("changed", Convert.ToString((await catalog.ExecuteAsync(created.Id)).ReturnValue));

        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "hello", registry.GetGroupName));
        SearchResultItem hit = Assert.Single(UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "renamed",
            registry.GetGroupName));
        Assert.Equal(created.Id, hit.ItemId);
    }

    [Fact]
    public void Save_RejectsInvalidNamesDuplicatesBuiltinAndStrayFiles()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        (_, _, _, ScriptManager manager) = Create(database);

        ScriptRecord first = manager.Save(null, "first", "return 1");

        Assert.Throws<InvalidOperationException>(() => manager.Save(null, "FIRST.ahk", "return 2"));
        Assert.Throws<ArgumentException>(() => manager.Save(null, "   ", "return 1"));
        Assert.Throws<ArgumentException>(() => manager.Save(null, "bad/name", "return 1"));
        Assert.Throws<ArgumentException>(() => manager.Save(null, "bad:name", "return 1"));
        Assert.Throws<ArgumentException>(() => manager.Save(null, ".ahk", "return 1"));
        Assert.Throws<ArgumentException>(() => manager.Save(null, "CON", "return 1"));
        Assert.Throws<InvalidOperationException>(() => manager.Save(ScriptCatalog.ClearRecycleBinId, "x", "return 1"));

        string strayPath = Path.Combine(manager.ScriptsDirectory, "stray.ahk");
        File.WriteAllText(strayPath, "return 1", new UTF8Encoding(false));
        Assert.Throws<InvalidOperationException>(() => manager.Save(null, "stray", "return 2"));
        Assert.Equal("return 1", File.ReadAllText(strayPath));

        ScriptRecord second = manager.Save(null, "second", "return 2");
        Assert.NotEqual(first.Id, second.Id);
        Assert.Throws<InvalidOperationException>(() => manager.Save(first.Id, "second.ahk", "return 3"));
        Assert.Equal("return 1", File.ReadAllText(Path.Combine(manager.ScriptsDirectory, "first.ahk")));
    }

    [Fact]
    public void Delete_RemovesFileMetadataAndFeatureButKeepsDataAndProtectsBuiltin()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        (_, FeatureRegistry registry, _, ScriptManager manager) = Create(database);

        ScriptRecord script = manager.Save(null, "temp", "; 临时脚本\nreturn \"t\"");
        string path = Path.Combine(manager.ScriptsDirectory, "temp.ahk");
        database.ScriptData.SetJson(script.Id, "key", "\"value\"");
        database.Secrets.Write(ScriptCatalog.ScriptSecretOwnerType, script.Id, "token", "secret");

        Assert.True(manager.Delete(script.Id));

        Assert.False(File.Exists(path));
        Assert.Null(database.Scripts.Get(script.Id));
        Assert.False(registry.TryGetFeature(script.Id, out _));
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "temp", registry.GetGroupName));
        Assert.Equal("\"value\"", database.ScriptData.GetJson(script.Id, "key"));
        Assert.Equal("secret", database.Secrets.Read(ScriptCatalog.ScriptSecretOwnerType, script.Id, "token"));
        Assert.False(manager.Delete(script.Id));

        Assert.Throws<InvalidOperationException>(() => manager.Delete(ScriptCatalog.ClearRecycleBinId));
        Assert.NotNull(database.Scripts.Get(ScriptCatalog.ClearRecycleBinId));
    }

    [Fact]
    public async Task Refresh_PicksUpExternalFileEditsAndNewScripts()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        (_, FeatureRegistry registry, ScriptCatalog catalog, ScriptManager manager) = Create(database);

        ScriptRecord script = manager.Save(null, "hello", "; 原说明\nreturn \"old\"");
        string path = Path.Combine(manager.ScriptsDirectory, "hello.ahk");

        File.WriteAllText(path, "; 外部修改\nreturn \"ext\"", new UTF8Encoding(false));
        IReadOnlyList<ScriptRecord> refreshed = manager.Refresh();

        ScriptRecord updated = Assert.Single(refreshed, record => record.Id == script.Id);
        Assert.Equal("外部修改", updated.Description);
        Assert.Equal("ext", Convert.ToString((await catalog.ExecuteAsync(script.Id)).ReturnValue));

        File.WriteAllText(
            Path.Combine(manager.ScriptsDirectory, "external.ahk"),
            "; 外部新增\nreturn \"new\"",
            new UTF8Encoding(false));
        IReadOnlyList<ScriptRecord> afterNew = manager.Refresh();

        Assert.Equal(2, afterNew.Count(record => !record.IsBuiltin));
        SearchResultItem hit = Assert.Single(UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "external",
            registry.GetGroupName));
        Assert.Equal("脚本 · 外部新增", hit.Subtitle);
    }
}
