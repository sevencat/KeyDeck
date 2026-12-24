using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Storage;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class FeatureGroupSettingsTests : IDisposable
{
    readonly string _databaseDirectory;

    public FeatureGroupSettingsTests()
    {
        _databaseDirectory = Path.Combine(Path.GetTempPath(), "KeyDeckFeatureTests_" + Guid.NewGuid().ToString("N"));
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
    public void FeatureGroupStore_PersistsGroupSwitchesAcrossDatabaseReopen()
    {
        string scriptId = "test.feature." + Guid.NewGuid().ToString("N");
        using (var database = new KeyDeckDatabase(_databaseDirectory))
        {
            database.ScriptData.SetJson(scriptId, "keep", "\"value\"");
            FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
            Assert.True(registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false));
            Assert.True(registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, false));
        }

        using (var database = new KeyDeckDatabase(_databaseDirectory))
        {
            FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
            Assert.False(registry.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId));
            Assert.False(registry.IsGroupEnabled(KeyDeckFeatures.AiGroupId));
            Assert.True(registry.IsGroupEnabled(KeyDeckFeatures.CoreGroupId));
            Assert.Equal("\"value\"", database.ScriptData.GetJson(scriptId, "keep"));

            Assert.True(registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, true));
            Assert.False(registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, false));
        }

        using (var database = new KeyDeckDatabase(_databaseDirectory))
        {
            FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
            Assert.True(registry.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId));
            Assert.False(registry.IsGroupEnabled(KeyDeckFeatures.AiGroupId));
        }
    }

    [Fact]
    public async Task ClosingGroup_HidesSearchEntryAndStopsActivationUntilReenabled()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        int opened = 0;
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.ai-settings",
            GroupId = KeyDeckFeatures.AiGroupId,
            Name = "AI 设置",
            Description = "AI 问答配置",
            Keywords = ["ai"],
            SearchEntry = true,
            SearchKind = SearchResultKind.Ai,
            Activate = _ =>
            {
                opened++;
                return Task.CompletedTask;
            },
        });

        Assert.Single(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "AI 设置", registry.GetGroupName));
        Assert.True(await registry.ActivateAsync("builtin.ai-settings"));
        Assert.Equal(1, opened);

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, false);
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "AI 设置", registry.GetGroupName));
        Assert.False(await registry.ActivateAsync("builtin.ai-settings"));
        Assert.Equal(1, opened);

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, true);
        Assert.Single(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "AI 设置", registry.GetGroupName));
        Assert.True(await registry.ActivateAsync("builtin.ai-settings"));
        Assert.Equal(2, opened);
    }
}
