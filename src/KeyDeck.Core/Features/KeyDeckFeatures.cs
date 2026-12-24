using KeyDeck.Core.Search;

namespace KeyDeck.Core.Features;

/// <summary>Initial KeyDeck function groups and built-in feature entries.</summary>
public static class KeyDeckFeatures
{
    public const string CoreGroupId = "core";
    public const string ScriptsGroupId = "scripts";
    public const string AiGroupId = "ai";

    public const string SearchFeatureId = "builtin.search";
    public const string CLaunchFeatureId = "builtin.claunch";
    public const string SettingsFeatureId = "builtin.settings";
    public const string AiFeatureId = "builtin.ai";

    public static FeatureRegistry CreateRegistry(
        IFeatureGroupState? state = null,
        Action? openSettings = null,
        Action? openAiChat = null)
    {
        var registry = new FeatureRegistry(state);
        registry.RegisterGroup(new FunctionGroup
        {
            Id = CoreGroupId,
            Name = "核心",
            Description = "搜索、CLaunch 面板与设置",
            DefaultEnabled = true,
            SortOrder = 0,
            IsCore = true,
        });
        registry.RegisterGroup(new FunctionGroup
        {
            Id = ScriptsGroupId,
            Name = "脚本",
            Description = "脚本搜索、内置清理回收站与用户脚本",
            DefaultEnabled = true,
            SortOrder = 10,
        });
        registry.RegisterGroup(new FunctionGroup
        {
            Id = AiGroupId,
            Name = "AI 问答",
            Description = "内置 AI 对话与流式 Markdown 展示",
            DefaultEnabled = true,
            SortOrder = 20,
        });

        registry.RegisterFeature(new BuiltinFeature
        {
            Id = SearchFeatureId,
            GroupId = CoreGroupId,
            Name = "搜索",
            Description = "搜索应用、内置功能与脚本",
            Keywords = ["搜索", "search"],
            Icon = "搜",
            SearchEntry = false,
        });
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = CLaunchFeatureId,
            GroupId = CoreGroupId,
            Name = "CLaunch 面板",
            Description = "右侧快捷启动面板",
            Keywords = ["CLaunch", "面板", "panel"],
            Icon = "面",
            SearchEntry = false,
        });
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = SettingsFeatureId,
            GroupId = CoreGroupId,
            Name = "设置",
            Description = "开关功能分组与个性化选项",
            Keywords = ["设置", "settings", "偏好", "功能开关", "preferences"],
            Icon = "设",
            SearchEntry = true,
            SearchKind = SearchResultKind.Feature,
            Activate = _ =>
            {
                openSettings?.Invoke();
                return Task.CompletedTask;
            },
        });
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = AiFeatureId,
            GroupId = AiGroupId,
            Name = "AI 问答",
            Description = "内置 AI 对话与流式 Markdown 展示",
            Keywords = ["AI 问答", "AI", "聊天", "对话", "问答", "chat", "ai", "gpt"],
            Icon = "AI",
            SearchEntry = true,
            SearchKind = SearchResultKind.Ai,
            Activate = _ =>
            {
                openAiChat?.Invoke();
                return Task.CompletedTask;
            },
        });

        return registry;
    }
}
