using System.Diagnostics;
using KeyDeck.Core.Configuration;
using KeyDeck.Storage;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class ConfigStoreTests : IDisposable
{
    readonly string _directory;

    public ConfigStoreTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"keydeck-config-{Guid.NewGuid():N}");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTripsPanelTabsItemsAndLayout()
    {
        using var store = new ConfigStore(_directory);
        var config = new AppConfig
        {
            Layout = new LayoutConfig { Mode = LayoutMode.TopBottom, SplitRatio = 0.45 },
            Panel = new PanelConfig { Columns = 9, Rows = 2, ActiveTabIndex = 1 },
        };
        config.Panel.Tabs[0].Items.Add(new ShortcutItem
        {
            Name = "Editor",
            TargetPath = @"C:\Apps\editor.exe",
            Arguments = "--new",
            WorkingDirectory = @"C:\Apps",
        });
        config.Panel.Tabs[1].Name = "工具";

        store.Save(config);
        AppConfig loaded = store.Load();

        Assert.Equal(LayoutMode.TopBottom, loaded.Layout.Mode);
        Assert.Equal(0.45, loaded.Layout.SplitRatio);
        Assert.Equal(9, loaded.Panel.Columns);
        Assert.Equal(2, loaded.Panel.Rows);
        Assert.Equal(1, loaded.Panel.ActiveTabIndex);
        Assert.Equal("工具", loaded.Panel.Tabs[1].Name);
        var item = Assert.Single(loaded.Panel.Tabs[0].Items);
        Assert.Equal("Editor", item.Name);
        Assert.Equal(@"C:\Apps\editor.exe", item.TargetPath);
        Assert.Equal("--new", item.Arguments);
        Assert.Equal(@"C:\Apps", item.WorkingDirectory);
        Assert.True(File.Exists(store.DatabasePath));
        Assert.True(store.Exists);
    }

    [Fact]
    public void Load_LegacyOrInvalidValues_ReturnsNormalizedConfig()
    {
        using var store = new ConfigStore(_directory);
        Directory.CreateDirectory(_directory);
        File.WriteAllText(store.LegacyFilePath, """{"layout":{"mode":"LeftRight"},"panel":{"columns":0,"rows":50,"activeTabIndex":99,"tabs":[{"name":"","items":null}]}}""");

        AppConfig loaded = store.Load();

        Assert.Equal(PanelConfig.MinColumns, loaded.Panel.Columns);
        Assert.Equal(PanelConfig.MaxRows, loaded.Panel.Rows);
        Assert.Equal("未命名", loaded.Panel.Tabs[0].Name);
        Assert.Empty(loaded.Panel.Tabs[0].Items);
        Assert.Equal(0, loaded.Panel.ActiveTabIndex);
        Assert.False(File.Exists(store.LegacyFilePath));
        Assert.True(File.Exists(store.LegacyFilePath + ".bak"));
    }

    [Fact]
    public void Layout_LegacyDefaultRatio_MigratesToWiderLeftPaneAndKeepsCustomRatio()
    {
        Assert.Equal(380d / 820d, LayoutConfig.DefaultSplitRatio, 12);

        var legacy = new AppConfig
        {
            Layout = new LayoutConfig { SplitRatio = LayoutConfig.LegacyDefaultSplitRatio },
        };
        legacy.Normalize();
        Assert.Equal(LayoutConfig.DefaultSplitRatio, legacy.Layout.SplitRatio);

        var custom = new AppConfig
        {
            Layout = new LayoutConfig { SplitRatio = 0.45 },
        };
        custom.Normalize();
        Assert.Equal(0.45, custom.Layout.SplitRatio);
        Assert.Equal(LayoutConfig.DefaultSplitRatio, new LayoutConfig().SplitRatio);
    }

    [Fact]
    public void Load_MissingFile_ReturnsFullDefaults()
    {
        using var store = new ConfigStore(_directory);
        AppConfig loaded = store.Load();

        Assert.True(store.Exists);
        Assert.True(File.Exists(store.DatabasePath));
        Assert.Equal(LayoutMode.LeftRight, loaded.Layout.Mode);
        Assert.Equal(6, loaded.Panel.Tabs.Count);
        Assert.Equal(20, loaded.Panel.Capacity);
    }

    [Fact]
    public async Task DebouncedSaver_CoalescesWritesAndWritesLatestSnapshot()
    {
        using var store = new ConfigStore(_directory);
        using var saver = new DebouncedConfigSaver(store, TimeSpan.FromMilliseconds(250));

        var first = new AppConfig();
        first.Panel.Tabs[0].Name = "First";
        saver.Schedule(first);

        var second = new AppConfig();
        second.Panel.Tabs[0].Name = "Second";
        second.Panel.Columns = 7;
        saver.Schedule(second);

        Assert.True(saver.HasPending);
        await Task.Delay(80);
        Assert.False(store.Exists);

        await WaitUntilAsync(() => store.Exists, TimeSpan.FromSeconds(3));
        AppConfig loaded = store.Load();
        Assert.Equal("Second", loaded.Panel.Tabs[0].Name);
        Assert.Equal(7, loaded.Panel.Columns);

        // Mutate the in-memory config after scheduling; the scheduled snapshot must stay intact.
        second.Panel.Tabs[0].Name = "Mutated";
        await Task.Delay(350);
        Assert.Equal("Second", store.Load().Panel.Tabs[0].Name);
    }

    [Fact]
    public async Task DebouncedSaver_DisposeFlushesPendingWrite()
    {
        using var store = new ConfigStore(_directory);
        var config = new AppConfig();
        config.Panel.Tabs[0].Name = "Pending";

        var saver = new DebouncedConfigSaver(store, TimeSpan.FromSeconds(30));
        saver.Schedule(config);
        Assert.True(saver.HasPending);

        saver.Dispose();

        Assert.False(saver.HasPending);
        Assert.True(store.Exists);
        Assert.Equal("Pending", store.Load().Panel.Tabs[0].Name);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task DebouncedSaver_FlushWritesImmediatelyAndCancelsTimer()
    {
        using var store = new ConfigStore(_directory);
        var config = new AppConfig();
        config.Panel.Tabs[0].Name = "Manual";
        using var saver = new DebouncedConfigSaver(store, TimeSpan.FromMilliseconds(200));

        saver.Schedule(config);
        saver.Flush();

        Assert.True(store.Exists);
        Assert.Equal("Manual", store.Load().Panel.Tabs[0].Name);
        await Task.Delay(300);
        Assert.False(saver.HasPending);
    }

    static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > timeout)
                throw new TimeoutException("Condition was not met before timeout.");
            await Task.Delay(20);
        }
    }
}
