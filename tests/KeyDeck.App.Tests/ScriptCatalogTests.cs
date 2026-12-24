using System.Text;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class ScriptCatalogTests : IDisposable
{
    readonly string _databaseDirectory;

    public ScriptCatalogTests()
    {
        _databaseDirectory = Path.Combine(Path.GetTempPath(), "KeyDeckScriptCatalogTests_" + Guid.NewGuid().ToString("N"));
    }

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

    [Fact]
    public async Task BuiltinScript_IsStoredSearchableAndDispatchedThroughRuntime()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        var executed = new List<string>();
        var catalog = new ScriptCatalog(database, registry, (record, _) =>
        {
            executed.Add(record.Id);
            return Task.FromResult(new AHK.ScriptResult(0, "ok", TimeSpan.Zero));
        });

        catalog.Refresh();

        ScriptRecord? builtin = database.Scripts.Get(ScriptCatalog.ClearRecycleBinId);
        Assert.NotNull(builtin);
        Assert.True(builtin!.IsBuiltin);
        Assert.True(builtin.Enabled);
        Assert.Equal("清理回收站", builtin.Name);
        Assert.Equal(ScriptCatalog.BuiltinClearRecycleBinSource, builtin.Source);
        Assert.True(new KeyDeckScriptRuntime(database).Validate(builtin.Source).IsValid);

        IReadOnlyList<SearchResultItem> hits = UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "清理回收站",
            registry.GetGroupName);
        SearchResultItem item = Assert.Single(hits);
        Assert.Equal(SearchResultKind.Script, item.Kind);
        Assert.Equal("脚本", item.Badge);
        Assert.Equal(ScriptCatalog.ClearRecycleBinId, item.ItemId);
        Assert.Equal("脚本 · 清空系统回收站", item.Subtitle);

        Assert.True(await registry.ActivateAsync(item.ItemId!));
        Assert.Equal([ScriptCatalog.ClearRecycleBinId], executed);

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false);
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "清理回收站", registry.GetGroupName));
        Assert.False(await registry.ActivateAsync(ScriptCatalog.ClearRecycleBinId));
        Assert.Single(executed);
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.ExecuteAsync(ScriptCatalog.ClearRecycleBinId));

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, true);
        Assert.Single(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "清理回收站", registry.GetGroupName));
    }

    [Fact]
    public async Task UserScript_DiscoveryRenameKeepsIdDataAndExecutesWithRealRuntime()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        var runtime = new KeyDeckScriptRuntime(database);
        var catalog = new ScriptCatalog(database, registry, runtime);
        Directory.CreateDirectory(catalog.UserScriptsDirectory);
        string originalPath = Path.Combine(catalog.UserScriptsDirectory, "hello.ahk");
        File.WriteAllText(
            originalPath,
            "; 示例用户脚本\nreturn DataRead(\"marker\", \"none\")",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        catalog.Refresh();

        ScriptRecord script = Assert.Single(database.Scripts.List(), record => !record.IsBuiltin);
        Assert.StartsWith("user.", script.Id);
        Assert.Equal("hello", script.Name);
        Assert.Equal("示例用户脚本", script.Description);
        Assert.Equal("hello.ahk", script.FileName);
        Assert.False(script.IsBuiltin);
        Assert.True(script.Enabled);
        Assert.False(string.IsNullOrEmpty(script.ContentHash));
        Assert.Equal(originalPath, Path.Combine(catalog.UserScriptsDirectory, script.FileName));

        database.ScriptData.SetJson(script.Id, "marker", "\"kept\"");

        SearchResultItem hit = Assert.Single(UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "hello",
            registry.GetGroupName));
        Assert.Equal(SearchResultKind.Script, hit.Kind);
        Assert.Equal("脚本", hit.Badge);
        Assert.Equal(script.Id, hit.ItemId);

        AHK.ScriptResult beforeRename = await catalog.ExecuteAsync(script.Id);
        Assert.Equal("kept", Convert.ToString(beforeRename.ReturnValue));
        Assert.True(await registry.ActivateAsync(hit.ItemId!));

        string renamedPath = Path.Combine(catalog.UserScriptsDirectory, "renamed.ahk");
        File.Move(originalPath, renamedPath);
        catalog.Refresh();

        ScriptRecord? renamed = database.Scripts.Get(script.Id);
        Assert.NotNull(renamed);
        Assert.Equal("renamed.ahk", renamed!.FileName);
        Assert.Equal("renamed", renamed.Name);
        Assert.Equal("示例用户脚本", renamed.Description);
        Assert.Single(database.Scripts.List(), record => !record.IsBuiltin);
        Assert.Equal("\"kept\"", database.ScriptData.GetJson(script.Id, "marker"));

        SearchResultItem renamedHit = Assert.Single(UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "renamed",
            registry.GetGroupName));
        Assert.Equal(script.Id, renamedHit.ItemId);

        AHK.ScriptResult afterRename = await catalog.ExecuteAsync(script.Id);
        Assert.Equal("kept", Convert.ToString(afterRename.ReturnValue));
        Assert.True(await registry.ActivateAsync(renamedHit.ItemId!));
    }

    [Fact]
    public void RenameAcrossRestart_KeepsStableIdAndScriptData()
    {
        string scriptId;
        string scriptsDirectory;
        using (var database = new KeyDeckDatabase(_databaseDirectory))
        {
            FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
            var catalog = new ScriptCatalog(database, registry, (record, _) =>
                Task.FromResult(new AHK.ScriptResult(0, null, TimeSpan.Zero)));
            scriptsDirectory = catalog.UserScriptsDirectory;
            Directory.CreateDirectory(scriptsDirectory);
            File.WriteAllText(
                Path.Combine(scriptsDirectory, "before.ahk"),
                "; 跨重启脚本\nreturn \"x\"",
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            catalog.Refresh();
            scriptId = Assert.Single(database.Scripts.List(), record => !record.IsBuiltin).Id;
            database.ScriptData.SetJson(scriptId, "state", "\"persisted\"");
        }

        File.Move(Path.Combine(scriptsDirectory, "before.ahk"), Path.Combine(scriptsDirectory, "after.ahk"));

        using (var database = new KeyDeckDatabase(_databaseDirectory))
        {
            FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
            var catalog = new ScriptCatalog(database, registry, (record, _) =>
                Task.FromResult(new AHK.ScriptResult(0, null, TimeSpan.Zero)));
            catalog.Refresh();

            ScriptRecord record = Assert.Single(database.Scripts.List(), item => !item.IsBuiltin);
            Assert.Equal(scriptId, record.Id);
            Assert.Equal("after.ahk", record.FileName);
            Assert.Equal("after", record.Name);
            Assert.Equal("\"persisted\"", database.ScriptData.GetJson(scriptId, "state"));
            Assert.Contains(registry.GetEnabledSearchFeatures(), feature => feature.Id == scriptId && feature.Name == "after");
        }
    }

    [Fact]
    public void DeleteScript_KeepsDataByDefault_AndCleanupRemovesDataAndSecrets()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        var catalog = new ScriptCatalog(database, registry, (record, _) =>
            Task.FromResult(new AHK.ScriptResult(0, null, TimeSpan.Zero)));
        Directory.CreateDirectory(catalog.UserScriptsDirectory);
        string path = Path.Combine(catalog.UserScriptsDirectory, "temp.ahk");
        File.WriteAllText(path, "; 临时脚本\nreturn \"t\"", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        catalog.Refresh();

        ScriptRecord script = Assert.Single(database.Scripts.List(), record => !record.IsBuiltin);
        database.ScriptData.SetJson(script.Id, "key", "\"value\"");
        database.Secrets.Write(ScriptCatalog.ScriptSecretOwnerType, script.Id, "token", "secret");

        Assert.True(catalog.DeleteScript(script.Id));
        Assert.Null(database.Scripts.Get(script.Id));
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "temp", registry.GetGroupName));
        Assert.False(registry.TryGetFeature(script.Id, out _));
        Assert.Equal("\"value\"", database.ScriptData.GetJson(script.Id, "key"));
        Assert.Equal("secret", database.Secrets.Read(ScriptCatalog.ScriptSecretOwnerType, script.Id, "token"));

        Assert.Equal(1, catalog.CleanupScriptData(script.Id));
        Assert.Null(database.ScriptData.GetJson(script.Id, "key"));
        Assert.Null(database.Secrets.Read(ScriptCatalog.ScriptSecretOwnerType, script.Id, "token"));
    }

    [Fact]
    public void Refresh_HidesScriptRemovedFromDiskButKeepsMetadataAndData()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        var catalog = new ScriptCatalog(database, registry, (record, _) =>
            Task.FromResult(new AHK.ScriptResult(0, null, TimeSpan.Zero)));
        Directory.CreateDirectory(catalog.UserScriptsDirectory);
        string path = Path.Combine(catalog.UserScriptsDirectory, "gone.ahk");
        File.WriteAllText(path, "; 即将删除\nreturn \"g\"", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        catalog.Refresh();
        ScriptRecord script = Assert.Single(database.Scripts.List(), record => !record.IsBuiltin);
        database.ScriptData.SetJson(script.Id, "key", "\"kept\"");

        File.Delete(path);
        catalog.Refresh();

        Assert.DoesNotContain(registry.GetEnabledSearchFeatures(), feature => feature.Id == script.Id);
        Assert.NotNull(database.Scripts.Get(script.Id));
        Assert.Equal("\"kept\"", database.ScriptData.GetJson(script.Id, "key"));
    }
}
