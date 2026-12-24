using KeyDeck.Core.Configuration;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class PanelConfigTests
{
    [Fact]
    public void Defaults_ProvideSixTabsAndFiveByFourGrid()
    {
        var config = new PanelConfig();
        config.Normalize();

        Assert.Equal(5, config.ClampedColumns);
        Assert.Equal(4, config.ClampedRows);
        Assert.Equal(20, config.Capacity);
        Assert.Equal(["编程", "办公", "系统", "网络", "娱乐", "游戏"], config.Tabs.Select(t => t.Name));
        Assert.All(config.Tabs, tab => Assert.Empty(tab.Items));
    }

    [Fact]
    public void Normalize_ClampsGridSizeAndRepairsEmptyTabs()
    {
        var config = new PanelConfig
        {
            Columns = 99,
            Rows = 0,
            Tabs = [],
            ActiveTabIndex = 5,
        };

        config.Normalize();

        Assert.Equal(PanelConfig.MaxColumns, config.ClampedColumns);
        Assert.Equal(PanelConfig.MinRows, config.ClampedRows);
        Assert.Single(config.Tabs);
        Assert.Equal("默认", config.Tabs[0].Name);
        Assert.Equal(0, config.ActiveTabIndex);
    }

    [Fact]
    public void AddRenameRemoveTab_AdjustsActiveIndex()
    {
        var config = new PanelConfig();
        config.Normalize();
        config.SelectTab(2);

        PanelTab added = config.AddTab("设计");
        int addedIndex = config.Tabs.Count - 1;
        Assert.Equal("设计", added.Name);
        Assert.Equal(addedIndex, config.ActiveTabIndex);

        Assert.True(config.RenameTab(addedIndex, "  设计工具 "));
        Assert.Equal("设计工具", added.Name);
        Assert.False(config.RenameTab(addedIndex, "   "));

        config.SelectTab(3);
        Assert.True(config.RemoveTab(0));
        Assert.Equal(2, config.ActiveTabIndex);

        while (config.Tabs.Count > 1)
            Assert.True(config.RemoveTab(0));
        Assert.False(config.RemoveTab(0));
        Assert.Equal(0, config.ActiveTabIndex);
    }

    [Fact]
    public void CycleTab_WrapsAroundBothDirections()
    {
        var config = new PanelConfig();
        config.Normalize();

        config.SelectTab(0);
        Assert.Equal(1, config.CycleTab(1));
        Assert.Equal(0, config.CycleTab(-1));
        Assert.Equal(config.Tabs.Count - 1, config.CycleTab(-1));
        Assert.Equal(0, config.CycleTab(1));
    }

    [Fact]
    public void Items_AddReplaceRemoveAndEnforceGridCapacity()
    {
        var config = new PanelConfig { Columns = 2, Rows = 2 };
        config.Normalize();

        for (int i = 0; i < 4; i++)
        {
            Assert.True(config.TryAddItem(new ShortcutItem
            {
                Name = $"App {i}",
                TargetPath = $@"C:\Apps\app{i}.exe",
            }));
        }

        Assert.False(config.TryAddItem(new ShortcutItem { Name = "Overflow", TargetPath = @"C:\Apps\overflow.exe" }));

        bool replaced = config.ReplaceItem(1, new ShortcutItem { Name = "Renamed", TargetPath = @"C:\Apps\renamed.exe" });
        Assert.True(replaced);
        Assert.Equal("Renamed", config.ActiveTab!.Items[1].Name);

        Assert.True(config.RemoveItem(0));
        Assert.Equal(3, config.ActiveTab!.Items.Count);
        Assert.Equal("Renamed", config.ActiveTab.Items[0].Name);
        Assert.False(config.RemoveItem(10));
        Assert.False(config.ReplaceItem(-1, new ShortcutItem()));
    }

    [Fact]
    public void ShortcutItem_ToAppEntry_CopiesLaunchFields()
    {
        var item = new ShortcutItem
        {
            Name = "Demo",
            TargetPath = @"C:\Apps\demo.exe",
            Arguments = "--flag",
            WorkingDirectory = @"C:\Apps",
            IconLocation = @"C:\Apps\demo.ico",
        };

        var entry = item.ToAppEntry();

        Assert.Equal("Demo", entry.Name);
        Assert.Equal(@"C:\Apps\demo.exe", entry.SourcePath);
        Assert.Equal(@"C:\Apps\demo.exe", entry.TargetPath);
        Assert.Equal("--flag", entry.Arguments);
        Assert.Equal(@"C:\Apps", entry.WorkingDirectory);
        Assert.Equal(@"C:\Apps\demo.ico", entry.IconLocation);
    }
}
