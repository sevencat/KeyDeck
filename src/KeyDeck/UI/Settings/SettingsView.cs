using AwAUI.Controls;
using AwAUI.UI;
using KeyDeck.Core.Features;

namespace KeyDeck.UI.Settings;

/// <summary>Settings page listing function groups with AwAUI toggle switches inside expanders.</summary>
public sealed class SettingsView : Component
{
    readonly FeatureRegistry _registry;
    readonly Action? _openCLaunchImport;
    readonly Action? _openScriptManager;
    readonly State<int> _revision = new(0);
    readonly State<string?> _error = new((string?)null);

    public SettingsView(FeatureRegistry registry, Action? openCLaunchImport = null, Action? openScriptManager = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _openCLaunchImport = openCLaunchImport;
        _openScriptManager = openScriptManager;
    }

    protected override string? GlobalStyleSheet => SettingsStyles.Css;

    protected override Node Build()
    {
        _ = _revision.Value;
        string? error = _error.Value;

        var list = new Div { Class = "settings-list" };
        if (_openCLaunchImport is not null)
        {
            list.Children.Add(BuildActionCard(
                "CLaunch 导入",
                "从 CLaunch.ini 导入分组与快捷项，覆盖当前右侧面板（布局方向与比例保留）。",
                "导入 CLaunch 配置…",
                _openCLaunchImport));
        }
        if (_openScriptManager is not null)
        {
            list.Children.Add(BuildActionCard(
                "脚本管理",
                "新建、编辑、保存或删除用户 AHK 脚本，也可重新扫描脚本目录；保存后立即生效并同步到搜索与面板选择器。",
                "管理脚本…",
                _openScriptManager));
        }

        foreach (FunctionGroup group in _registry.Groups)
        {
            bool enabled = _registry.IsGroupEnabled(group.Id);
            string status = group.IsCore
                ? "核心分组，始终开启"
                : enabled ? "已开启：相关功能与搜索结果可见" : "已关闭：入口与搜索结果已隐藏，用户数据保留";
            string toggleText = group.IsCore ? "已锁定" : enabled ? "开" : "关";

            var toggle = new ToggleSwitch
            {
                Class = "settings-toggle",
                IsChecked = enabled,
                IsEnabled = !group.IsCore,
                IsCheckedChanged = value => OnToggle(group, value),
                Children = [new Text(toggleText) { Class = "settings-toggle-text" }],
            };

            var body = new Div
            {
                Class = "settings-group-body",
                Children =
                [
                    new Div
                    {
                        Class = "settings-group-meta",
                        Children =
                        [
                            new Text(group.Description) { Class = "settings-group-desc" },
                            new Text(status) { Class = "settings-group-status" },
                        ],
                    },
                    toggle,
                ],
            };

            list.Children.Add(new Expander
            {
                Class = "settings-group",
                Header = group.Name,
                DefaultIsExpanded = true,
                Content = body,
            });
        }

        var rootChildren = new NodeList
        {
            new Div
            {
                Class = "settings-header",
                Children =
                [
                    new Text("设置") { Class = "settings-title" },
                    new Text("按分组开关内置功能，修改立即生效并保存；关闭分组不会删除脚本数据、AI 会话等用户数据。")
                    {
                        Class = "settings-subtitle",
                    },
                ],
            },
        };

        if (!string.IsNullOrEmpty(error))
        {
            rootChildren.Add(new Div
            {
                Class = "settings-error",
                Children = [new Text(error) { Class = "settings-error-text" }],
            });
        }

        rootChildren.Add(new ScrollViewer
        {
            Class = "settings-scroll",
            VerticalScroll = true,
            HorizontalScroll = false,
            Content = list,
        });

        return new Div { Class = "settings-root", Children = rootChildren };
    }

    static Div BuildActionCard(string title, string description, string buttonLabel, Action action) => new()
    {
        Class = "settings-import",
        Children =
        [
            new Div
            {
                Class = "settings-import-meta",
                Children =
                [
                    new Text(title) { Class = "settings-import-title" },
                    new Text(description) { Class = "settings-import-desc" },
                ],
            },
            new Div
            {
                Class = "settings-import-btn",
                OnClick = _ => action(),
                Children = [new Text(buttonLabel) { Class = "settings-import-btn-text" }],
            },
        ],
    };

    void OnToggle(FunctionGroup group, bool enabled)
    {
        if (_registry.IsGroupEnabled(group.Id) == enabled)
            return;

        try
        {
            _registry.SetGroupEnabled(group.Id, enabled);
            _error.Value = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _error.Value = ex.Message;
        }

        _revision.Value++;
    }
}
