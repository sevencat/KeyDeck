using KeyDeck.Core.Apps;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class FeatureFrameworkTests
{
    static AppEntry Entry(string name, string? target = null) => new()
    {
        Name = name,
        SourcePath = $@"C:\Start Menu\{name}.lnk",
        TargetPath = target ?? $@"C:\Apps\{name}\{name}.exe",
    };

    [Fact]
    public void CreateRegistry_RegistersInitialGroupsAndSearchEntries()
    {
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry();

        Assert.Equal([KeyDeckFeatures.CoreGroupId, KeyDeckFeatures.ScriptsGroupId, KeyDeckFeatures.AiGroupId], registry.Groups.Select(group => group.Id));
        Assert.True(registry.Groups[0].IsCore);
        Assert.True(registry.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId));
        Assert.True(registry.IsGroupEnabled(KeyDeckFeatures.AiGroupId));

        IReadOnlyList<BuiltinFeature> searchEntries = registry.GetEnabledSearchFeatures();
        Assert.Equal(2, searchEntries.Count);
        BuiltinFeature settings = Assert.Single(searchEntries, feature => feature.Id == KeyDeckFeatures.SettingsFeatureId);
        Assert.Equal(SearchResultKind.Feature, settings.SearchKind);

        BuiltinFeature ai = Assert.Single(searchEntries, feature => feature.Id == KeyDeckFeatures.AiFeatureId);
        Assert.Equal(KeyDeckFeatures.AiGroupId, ai.GroupId);
        Assert.Equal("AI 问答", ai.Name);
        Assert.Equal("AI", ai.Icon);
        Assert.Equal(SearchResultKind.Ai, ai.SearchKind);
        Assert.Contains("聊天", ai.Keywords);

        Assert.True(registry.TryGetFeature(KeyDeckFeatures.SearchFeatureId, out BuiltinFeature? search));
        Assert.False(search!.SearchEntry);
        Assert.True(registry.TryGetFeature(KeyDeckFeatures.CLaunchFeatureId, out BuiltinFeature? claunch));
        Assert.False(claunch!.SearchEntry);
        Assert.Null(registry.GetGroupName("missing"));
    }

    [Fact]
    public async Task AiFeature_IsSearchableAndFollowsGroupSwitch()
    {
        int opened = 0;
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(null, null, () => opened++);

        IReadOnlyList<SearchResultItem> byName = UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "AI 问答",
            registry.GetGroupName);
        SearchResultItem ai = Assert.Single(byName, item => item.ItemId == KeyDeckFeatures.AiFeatureId);
        Assert.Equal(SearchResultKind.Ai, ai.Kind);
        Assert.Equal("AI", ai.Badge);
        Assert.Equal("AI 问答 · 内置 AI 对话与流式 Markdown 展示", ai.Subtitle);

        IReadOnlyList<SearchResultItem> byKeyword = UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "聊天",
            registry.GetGroupName);
        Assert.Contains(byKeyword, item => item.ItemId == KeyDeckFeatures.AiFeatureId && item.Kind == SearchResultKind.Ai);

        Assert.True(await registry.ActivateAsync(KeyDeckFeatures.AiFeatureId));
        Assert.Equal(1, opened);

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, false);
        Assert.DoesNotContain(registry.GetEnabledSearchFeatures(), feature => feature.Id == KeyDeckFeatures.AiFeatureId);
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "AI 问答", registry.GetGroupName));
        Assert.False(await registry.ActivateAsync(KeyDeckFeatures.AiFeatureId));
        Assert.Equal(1, opened);

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, true);
        Assert.Contains(registry.GetEnabledSearchFeatures(), feature => feature.Id == KeyDeckFeatures.AiFeatureId);
        Assert.True(await registry.ActivateAsync(KeyDeckFeatures.AiFeatureId));
        Assert.Equal(2, opened);
    }

    [Fact]
    public void CoreGroup_IsLockedOnEvenWhenStoredDisabled()
    {
        var state = new InMemoryFeatureGroupState();
        state.SetEnabled(KeyDeckFeatures.CoreGroupId, false);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(state);

        Assert.True(registry.IsGroupEnabled(KeyDeckFeatures.CoreGroupId));
        Assert.Throws<InvalidOperationException>(() => registry.SetGroupEnabled(KeyDeckFeatures.CoreGroupId, false));
        Assert.True(registry.IsGroupEnabled(KeyDeckFeatures.CoreGroupId));
        Assert.False(registry.SetGroupEnabled(KeyDeckFeatures.CoreGroupId, true));
    }

    [Fact]
    public void SetGroupEnabled_PersistsStateRaisesEventAndFiltersSearchEntries()
    {
        var state = new InMemoryFeatureGroupState();
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(state);
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.script-demo",
            GroupId = KeyDeckFeatures.ScriptsGroupId,
            Name = "清理回收站",
            Description = "清空回收站",
            Keywords = ["recycle"],
            SearchEntry = true,
            SearchKind = SearchResultKind.Script,
        });

        var changes = new List<(string Id, bool Enabled)>();
        registry.GroupEnabledChanged += (group, enabled) => changes.Add((group.Id, enabled));

        Assert.True(registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false));
        Assert.False(state.GetEnabled(KeyDeckFeatures.ScriptsGroupId));
        Assert.False(registry.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId));
        Assert.False(registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false));
        Assert.Equal([(KeyDeckFeatures.ScriptsGroupId, false)], changes);
        Assert.DoesNotContain(registry.GetEnabledSearchFeatures(), feature => feature.GroupId == KeyDeckFeatures.ScriptsGroupId);

        Assert.True(registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, true));
        Assert.True(state.GetEnabled(KeyDeckFeatures.ScriptsGroupId));
        Assert.Equal(2, changes.Count);
        Assert.Contains(registry.GetEnabledSearchFeatures(), feature => feature.Id == "builtin.script-demo");
    }

    [Fact]
    public async Task ActivateAsync_RespectsGroupSwitchAndPassesContext()
    {
        int calls = 0;
        FunctionGroup? contextGroup = null;
        var state = new InMemoryFeatureGroupState();
        var registry = new FeatureRegistry(state);
        registry.RegisterGroup(new FunctionGroup { Id = "ai", Name = "AI", SortOrder = 1 });
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.ai",
            GroupId = "ai",
            Name = "AI 问答",
            SearchEntry = true,
            SearchKind = SearchResultKind.Ai,
            Activate = context =>
            {
                calls++;
                contextGroup = context.Group;
                return Task.CompletedTask;
            },
        });

        registry.SetGroupEnabled("ai", false);
        Assert.False(await registry.ActivateAsync("builtin.ai"));
        Assert.Equal(0, calls);

        registry.SetGroupEnabled("ai", true);
        Assert.True(await registry.ActivateAsync("builtin.ai"));
        Assert.Equal(1, calls);
        Assert.Equal("ai", contextGroup?.Id);

        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.ai.no-handler",
            GroupId = "ai",
            Name = "无处理",
            SearchEntry = true,
        });
        Assert.False(await registry.ActivateAsync("builtin.ai.no-handler"));
        await Assert.ThrowsAsync<ArgumentException>(() => registry.ActivateAsync("missing"));
    }

    [Fact]
    public async Task SettingsFeature_OpensSettingsPageAndIsSearchable()
    {
        int opened = 0;
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(null, () => opened++);

        IReadOnlyList<SearchResultItem> items = UnifiedSearch.Search(
            [],
            registry.GetEnabledSearchFeatures(),
            "设置",
            registry.GetGroupName);

        SearchResultItem item = Assert.Single(items);
        Assert.Equal(SearchResultKind.Feature, item.Kind);
        Assert.Equal("功能", item.Badge);
        Assert.Equal(KeyDeckFeatures.SettingsFeatureId, item.ItemId);
        Assert.Equal("核心 · 开关功能分组与个性化选项", item.Subtitle);
        Assert.True(item.Score > 0);

        Assert.True(await registry.ActivateAsync(item.ItemId!));
        Assert.Equal(1, opened);
    }

    [Fact]
    public void UnifiedSearch_MixesAppsAndFeaturesWithKindBadges()
    {
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry();
        AppEntry[] apps =
        [
            Entry("Visual Studio Code"),
            Entry("Windows Terminal"),
        ];

        IReadOnlyList<SearchResultItem> appHits = UnifiedSearch.Search(apps, registry.GetEnabledSearchFeatures(), "vsc", registry.GetGroupName);
        SearchResultItem app = Assert.Single(appHits);
        Assert.Equal(SearchResultKind.App, app.Kind);
        Assert.Equal("应用", app.Badge);
        Assert.Equal("Visual Studio Code", app.Title);
        Assert.Equal(@"C:\Apps\Visual Studio Code", app.Subtitle);
        Assert.Equal(100, app.Score);
        Assert.Equal("Visual Studio Code", app.MatchedText);
        Assert.Equal([0, 7, 14], app.MatchIndexes);
        Assert.NotNull(app.App);
        Assert.Null(app.Feature);

        IReadOnlyList<SearchResultItem> keywordHits = UnifiedSearch.Search(apps, registry.GetEnabledSearchFeatures(), "preferences", registry.GetGroupName);
        SearchResultItem settings = Assert.Single(keywordHits);
        Assert.Equal(SearchResultKind.Feature, settings.Kind);
        Assert.Equal("设置", settings.Title);
        Assert.Equal("preferences", settings.MatchedText);
        Assert.NotNull(settings.Feature);
        Assert.Null(settings.App);
    }

    [Fact]
    public void UnifiedSearch_RanksByScoreThenPreservesAppBeforeFeatureOnTies()
    {
        var registry = new FeatureRegistry();
        registry.RegisterGroup(new FunctionGroup { Id = "core", Name = "核心", SortOrder = 0, IsCore = true });
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.panel",
            GroupId = "core",
            Name = "Panel",
            Description = "面板",
            SearchEntry = true,
        });

        IReadOnlyList<SearchResultItem> items = UnifiedSearch.Search(
            [Entry("Panel")],
            registry.GetEnabledSearchFeatures(),
            "panel",
            registry.GetGroupName);

        Assert.Equal(2, items.Count);
        Assert.Equal(SearchResultKind.App, items[0].Kind);
        Assert.Equal(SearchResultKind.Feature, items[1].Kind);
        Assert.Equal(items[0].Score, items[1].Score);
    }

    [Fact]
    public void UnifiedSearch_FiltersDisabledGroupEntriesAndEmptyQuery()
    {
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry();
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.recycle",
            GroupId = KeyDeckFeatures.ScriptsGroupId,
            Name = "清理回收站",
            Description = "清空回收站",
            Keywords = ["recycle"],
            SearchEntry = true,
            SearchKind = SearchResultKind.Script,
        });

        Assert.Empty(UnifiedSearch.Search([Entry("记事本")], registry.GetEnabledSearchFeatures(), "  ", registry.GetGroupName));

        IReadOnlyList<SearchResultItem> before = UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "清理", registry.GetGroupName);
        SearchResultItem recycle = Assert.Single(before);
        Assert.Equal(SearchResultKind.Script, recycle.Kind);
        Assert.Equal("脚本", recycle.Badge);
        Assert.Equal("脚本 · 清空回收站", recycle.Subtitle);

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false);
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "清理", registry.GetGroupName));
        Assert.DoesNotContain(registry.GetEnabledSearchFeatures(), feature => feature.GroupId == KeyDeckFeatures.ScriptsGroupId);

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, true);
        Assert.Single(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "清理", registry.GetGroupName));
    }

    [Fact]
    public void SearchResultKinds_MapBadgesAndCssClasses()
    {
        Assert.Equal("应用", SearchResultKinds.BadgeOf(SearchResultKind.App));
        Assert.Equal("功能", SearchResultKinds.BadgeOf(SearchResultKind.Feature));
        Assert.Equal("脚本", SearchResultKinds.BadgeOf(SearchResultKind.Script));
        Assert.Equal("AI", SearchResultKinds.BadgeOf(SearchResultKind.Ai));
        Assert.Equal("app", SearchResultKinds.CssClassOf(SearchResultKind.App));
        Assert.Equal("feature", SearchResultKinds.CssClassOf(SearchResultKind.Feature));
        Assert.Equal("script", SearchResultKinds.CssClassOf(SearchResultKind.Script));
        Assert.Equal("ai", SearchResultKinds.CssClassOf(SearchResultKind.Ai));
    }

    [Fact]
    public void UpsertAndRemoveFeature_UpdateInPlaceAndRaiseFeaturesChanged()
    {
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry();
        int changes = 0;
        registry.FeaturesChanged += () => changes++;

        var first = new BuiltinFeature
        {
            Id = "builtin.user-demo",
            GroupId = KeyDeckFeatures.ScriptsGroupId,
            Name = "演示脚本",
            Description = "旧描述",
            SearchEntry = true,
            SearchKind = SearchResultKind.Script,
        };
        registry.UpsertFeature(first);
        Assert.Equal(1, changes);
        Assert.Contains(registry.GetEnabledSearchFeatures(), feature => feature.Id == "builtin.user-demo");

        var renamed = new BuiltinFeature
        {
            Id = "builtin.user-demo",
            GroupId = KeyDeckFeatures.ScriptsGroupId,
            Name = "新名称",
            Description = "新描述",
            SearchEntry = true,
            SearchKind = SearchResultKind.Script,
        };
        registry.UpsertFeature(renamed);
        Assert.Equal(2, changes);
        Assert.True(registry.TryGetFeature("builtin.user-demo", out BuiltinFeature? stored));
        Assert.Equal("新名称", stored!.Name);
        Assert.Single(registry.GetEnabledSearchFeatures(), feature => feature.Id == "builtin.user-demo");

        Assert.True(registry.RemoveFeature("builtin.user-demo"));
        Assert.False(registry.RemoveFeature("builtin.user-demo"));
        Assert.Equal(3, changes);
        Assert.DoesNotContain(registry.GetEnabledSearchFeatures(), feature => feature.Id == "builtin.user-demo");
        Assert.Throws<ArgumentException>(() => registry.UpsertFeature(new BuiltinFeature
        {
            Id = "builtin.unknown-group",
            GroupId = "missing",
            Name = "无效",
        }));
    }
}
