using System.Text.Json;
using KeyDeck.Core.Configuration;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class PanelTargetTests
{
    [Fact]
    public void ShortcutItem_MultiKindJson_RoundTripsWithStringEnum()
    {
        var config = new AppConfig();
        config.Panel.Tabs[0].Items.Add(new ShortcutItem
        {
            Kind = PanelItemKind.Feature,
            TargetId = "builtin.settings",
        });
        config.Panel.Tabs[0].Items.Add(new ShortcutItem
        {
            Kind = PanelItemKind.Script,
            TargetId = "builtin.clear-recycle-bin",
        });
        config.Panel.Tabs[0].Items.Add(new ShortcutItem
        {
            Name = "Demo",
            TargetPath = @"C:\Apps\demo.exe",
            Arguments = "--flag",
        });
        config.Normalize();

        string json = JsonSerializer.Serialize(config, KeyDeckJsonContext.Default.AppConfig);
        Assert.Contains("\"kind\": \"Feature\"", json);
        Assert.Contains("\"kind\": \"Script\"", json);
        Assert.Contains("\"targetId\": \"builtin.settings\"", json);

        AppConfig loaded = JsonSerializer.Deserialize(json, KeyDeckJsonContext.Default.AppConfig)!;
        loaded.Normalize();

        List<ShortcutItem> items = loaded.Panel.Tabs[0].Items;
        Assert.Equal(3, items.Count);
        Assert.Equal(PanelItemKind.Feature, items[0].Kind);
        Assert.Equal("builtin.settings", items[0].TargetId);
        Assert.Equal(string.Empty, items[0].TargetPath);
        Assert.Equal(PanelItemKind.Script, items[1].Kind);
        Assert.Equal("builtin.clear-recycle-bin", items[1].TargetId);
        Assert.Equal(PanelItemKind.App, items[2].Kind);
        Assert.Null(items[2].TargetId);
        Assert.Equal("Demo", items[2].Name);
        Assert.Equal("--flag", items[2].Arguments);
    }

    [Fact]
    public void ShortcutItem_LaunchOptions_RoundTripAndLegacyDefaults()
    {
        var config = new AppConfig();
        config.Panel.Tabs[0].Items.Add(new ShortcutItem
        {
            Name = "Admin",
            TargetPath = @"C:\Apps\admin.exe",
            RunAsAdmin = true,
            WindowState = PanelWindowState.Maximized,
            ToolTip = "  管理员工具  ",
            IconLocation = "  C:\\Icons\\admin.ico  ",
        });
        config.Panel.Tabs[0].Items.Add(new ShortcutItem
        {
            Name = "Min",
            TargetPath = @"C:\Apps\min.exe",
            WindowState = PanelWindowState.Minimized,
        });
        config.Normalize();

        string json = JsonSerializer.Serialize(config, KeyDeckJsonContext.Default.AppConfig);
        Assert.Contains("\"runAsAdmin\": true", json);
        Assert.Contains("\"windowState\": \"Maximized\"", json);
        Assert.Contains("\"windowState\": \"Minimized\"", json);
        Assert.Contains("\"toolTip\":", json);
        Assert.Contains("\"iconLocation\": \"C:\\\\Icons\\\\admin.ico\"", json);

        AppConfig loaded = JsonSerializer.Deserialize(json, KeyDeckJsonContext.Default.AppConfig)!;
        loaded.Normalize();
        ShortcutItem admin = loaded.Panel.Tabs[0].Items[0];
        Assert.True(admin.RunAsAdmin);
        Assert.Equal(PanelWindowState.Maximized, admin.WindowState);
        Assert.Equal("管理员工具", admin.ToolTip);
        Assert.Equal(@"C:\Icons\admin.ico", admin.IconLocation);
        ShortcutItem min = loaded.Panel.Tabs[0].Items[1];
        Assert.False(min.RunAsAdmin);
        Assert.Equal(PanelWindowState.Minimized, min.WindowState);
        Assert.Null(min.ToolTip);
        Assert.Null(min.IconLocation);

        const string legacy = """
            {
              "name": "Legacy",
              "targetPath": "C:\\Apps\\legacy.exe"
            }
            """;
        ShortcutItem? old = JsonSerializer.Deserialize(legacy, KeyDeckJsonContext.Default.ShortcutItem);
        Assert.NotNull(old);
        Assert.False(old!.RunAsAdmin);
        Assert.Equal(PanelWindowState.Normal, old.WindowState);
        Assert.Null(old.ToolTip);
        Assert.Null(old.IconLocation);
    }

    [Fact]
    public void LegacyJson_MissingOrInvalidKind_DefaultsToApp()
    {
        const string legacy = """
            {
              "layout": { "mode": "LeftRight" },
              "panel": {
                "columns": 5,
                "rows": 4,
                "tabs": [
                  {
                    "name": "工具",
                    "items": [
                      { "name": "Calc", "targetPath": "C:\\Apps\\calc.exe" },
                      { "kind": "Unknown", "name": "Bad", "targetPath": "C:\\Apps\\bad.exe" },
                      { "kind": 99, "name": "Numeric", "targetPath": "C:\\Apps\\numeric.exe" }
                    ]
                  }
                ]
              }
            }
            """;

        AppConfig? loaded = JsonSerializer.Deserialize(legacy, KeyDeckJsonContext.Default.AppConfig);
        Assert.NotNull(loaded);
        loaded!.Normalize();

        List<ShortcutItem> items = loaded.Panel.Tabs[0].Items;
        Assert.Equal(3, items.Count);
        Assert.All(items, item => Assert.Equal(PanelItemKind.App, item.Kind));
        Assert.Equal("Calc", items[0].Name);
        Assert.Equal("Bad", items[1].Name);
        Assert.Equal("Numeric", items[2].Name);
        Assert.All(items, item => Assert.Null(item.TargetId));
    }

    [Fact]
    public void PanelTabNormalize_HandlesFeatureScriptAndInvalidReferences()
    {
        var tab = new PanelTab
        {
            Name = " 工具 ",
            Items =
            [
                new ShortcutItem
                {
                    Kind = PanelItemKind.Feature,
                    Name = "  自定义显示名 ",
                    TargetId = " builtin.settings ",
                    TargetPath = "   ",
                    Arguments = " ignored ",
                    WorkingDirectory = " ignored ",
                    RunAsAdmin = true,
                    WindowState = PanelWindowState.Maximized,
                    ToolTip = " ignored ",
                    IconLocation = " ignored.ico ",
                },
                new ShortcutItem
                {
                    Kind = PanelItemKind.Script,
                    Name = " ",
                    TargetId = "   ",
                    TargetPath = @"C:\not\required.ahk",
                },
                new ShortcutItem
                {
                    Kind = PanelItemKind.App,
                    Name = "   ",
                    TargetPath = @"C:\Apps\demo.exe",
                    TargetId = "stale-id",
                    RunAsAdmin = true,
                    WindowState = (PanelWindowState)99,
                    ToolTip = "  悬停提示  ",
                    IconLocation = "  ",
                },
                new ShortcutItem
                {
                    Kind = (PanelItemKind)99,
                    Name = "",
                    TargetPath = @"C:\Apps\legacy.exe",
                    TargetId = "stale-id",
                },
            ],
        };

        tab.Normalize();

        Assert.Equal("工具", tab.Name);
        ShortcutItem feature = tab.Items[0];
        Assert.Equal(PanelItemKind.Feature, feature.Kind);
        Assert.Equal("自定义显示名", feature.Name);
        Assert.Equal("builtin.settings", feature.TargetId);
        Assert.Equal(string.Empty, feature.TargetPath);
        Assert.Null(feature.Arguments);
        Assert.Null(feature.WorkingDirectory);
        Assert.False(feature.RunAsAdmin);
        Assert.Equal(PanelWindowState.Normal, feature.WindowState);
        Assert.Null(feature.ToolTip);
        Assert.Null(feature.IconLocation);

        ShortcutItem invalidScript = tab.Items[1];
        Assert.Equal(PanelItemKind.Script, invalidScript.Kind);
        Assert.Equal(string.Empty, invalidScript.Name);
        Assert.Null(invalidScript.TargetId);
        Assert.Equal(@"C:\not\required.ahk", invalidScript.TargetPath);

        ShortcutItem app = tab.Items[2];
        Assert.Equal(PanelItemKind.App, app.Kind);
        Assert.Equal("demo", app.Name);
        Assert.Null(app.TargetId);
        Assert.True(app.RunAsAdmin);
        Assert.Equal(PanelWindowState.Normal, app.WindowState);
        Assert.Equal("悬停提示", app.ToolTip);
        Assert.Null(app.IconLocation);

        ShortcutItem invalidKind = tab.Items[3];
        Assert.Equal(PanelItemKind.App, invalidKind.Kind);
        Assert.Equal("legacy", invalidKind.Name);
        Assert.Null(invalidKind.TargetId);
    }

    [Fact]
    public void PanelTargetFilter_MatchesNameDescriptionGroupAndKeywords()
    {
        PanelTarget[] targets =
        [
            new(PanelItemKind.Feature, "builtin.settings", "设置", "开关功能分组与个性化选项", "核心", "设", true, ["settings", "偏好"]),
            new(PanelItemKind.Feature, "builtin.ai", "AI 问答", "内置 AI 对话", "AI 问答", "AI", true, ["chat", "聊天"]),
            new(PanelItemKind.Script, "builtin.clear-recycle-bin", "清理回收站", "清空系统回收站", "脚本", "清", true, ["recycle", "回收站"]),
        ];

        Assert.Equal(3, PanelTargetFilter.Filter(targets, "").Count);
        Assert.Equal(3, PanelTargetFilter.Filter(targets, "   ").Count);

        IReadOnlyList<PanelTarget> byName = PanelTargetFilter.Filter(targets, "设置");
        Assert.Equal("builtin.settings", Assert.Single(byName).Id);

        Assert.Equal("builtin.ai", Assert.Single(PanelTargetFilter.Filter(targets, "chat")).Id);
        Assert.Equal("builtin.ai", Assert.Single(PanelTargetFilter.Filter(targets, "聊天")).Id);
        Assert.Equal("builtin.clear-recycle-bin", Assert.Single(PanelTargetFilter.Filter(targets, "回收站")).Id);
        Assert.Empty(PanelTargetFilter.Filter(targets, "zzzzzz"));
    }
}
