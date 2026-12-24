using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KeyDeck.Core.Configuration;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class StorageTests : IDisposable
{
    readonly string _directory;

    public StorageTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"keydeck-storage-{Guid.NewGuid():N}");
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
    public async Task ConfigStore_UpsertsSingleConfigMainRecord()
    {
        using var database = new KeyDeckDatabase(_directory);
        using var store = new ConfigStore(database);

        var first = new AppConfig();
        first.Panel.Tabs[0].Name = "一";
        store.Save(first);

        var second = new AppConfig();
        second.Panel.Tabs[0].Name = "二";
        store.Save(second);

        int count = await database.Context.Config.CountAsync(CancellationToken.None);
        Assert.Equal(1, count);
        Assert.Equal("二", store.Load().Panel.Tabs[0].Name);
    }

    [Fact]
    public void ConfigStore_MigratesLegacyPanelsJsonAndKeepsDataAfterReopen()
    {
        Directory.CreateDirectory(_directory);
        var legacy = new AppConfig
        {
            Layout = new LayoutConfig { Mode = LayoutMode.TopBottom, SplitRatio = 0.6 },
            Panel = new PanelConfig { Columns = 6, Rows = 3, ActiveTabIndex = 2 },
        };
        legacy.Panel.Tabs[2].Name = "我的工具";
        legacy.Panel.Tabs[2].Items.Add(new ShortcutItem
        {
            Name = "计算器",
            TargetPath = @"C:\Windows\System32\calc.exe",
            Arguments = "/x",
        });
        string legacyPath = Path.Combine(_directory, "panels.json");
        File.WriteAllText(
            legacyPath,
            JsonSerializer.Serialize(legacy, KeyDeckJsonContext.Default.AppConfig),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        using (var store = new ConfigStore(_directory))
        {
            AppConfig loaded = store.Load();
            Assert.Equal(LayoutMode.TopBottom, loaded.Layout.Mode);
            Assert.Equal(0.6, loaded.Layout.SplitRatio);
            Assert.Equal(6, loaded.Panel.Columns);
            Assert.Equal(3, loaded.Panel.Rows);
            Assert.Equal("我的工具", loaded.Panel.Tabs[2].Name);
            ShortcutItem item = Assert.Single(loaded.Panel.Tabs[2].Items);
            Assert.Equal("计算器", item.Name);
            Assert.Equal("/x", item.Arguments);
            Assert.False(File.Exists(legacyPath));
            Assert.True(File.Exists(legacyPath + ".bak"));
            AppConfig backedUp = JsonSerializer.Deserialize(
                File.ReadAllText(legacyPath + ".bak"), KeyDeckJsonContext.Default.AppConfig)!;
            Assert.Equal("我的工具", backedUp.Panel.Tabs[2].Name);
            Assert.True(store.Exists);
        }

        using (var reopened = new ConfigStore(_directory))
        {
            AppConfig loaded = reopened.Load();
            Assert.Equal("我的工具", loaded.Panel.Tabs[2].Name);
            Assert.Equal("计算器", Assert.Single(loaded.Panel.Tabs[2].Items).Name);
        }
    }

    [Fact]
    public async Task ConfigStore_CorruptConfigPayload_FallsBackToDefaultsAndHeals()
    {
        var logs = new List<string>();
        using (var database = new KeyDeckDatabase(_directory))
        {
            var store = new ConfigStore(database, logs.Add);
            var config = new AppConfig();
            config.Panel.Tabs[0].Name = "正常";
            store.Save(config);
            await database.Context.Config.UpsertAsync(new ConfigRecord
            {
                Id = "main",
                PayloadJson = "{not-json",
                UpdatedAt = 1,
            });
        }

        using (var database = new KeyDeckDatabase(_directory))
        {
            var store = new ConfigStore(database, logs.Add);
            AppConfig loaded = store.Load();
            Assert.Equal(6, loaded.Panel.Tabs.Count);
            Assert.Equal(20, loaded.Panel.Capacity);
            Assert.True(store.Exists);
            Assert.Contains(logs, line => line.Contains("Config/main", StringComparison.Ordinal));

            string? healedPayload = (await database.Context.Config.FindByIdAsync("main"))?.PayloadJson;
            Assert.NotNull(healedPayload);
            using var document = JsonDocument.Parse(healedPayload!);
            Assert.True(document.RootElement.TryGetProperty("panel", out _));

            int logCount = logs.Count;
            AppConfig again = store.Load();
            Assert.Equal(20, again.Panel.Capacity);
            Assert.Equal(logCount, logs.Count);
        }
    }

    [Fact]
    public void ConfigStore_CorruptLegacyPanelsJson_FallsBackToDefaultsWithoutRenaming()
    {
        Directory.CreateDirectory(_directory);
        string legacyPath = Path.Combine(_directory, "panels.json");
        File.WriteAllText(legacyPath, "{broken");

        var logs = new List<string>();
        using var database = new KeyDeckDatabase(_directory);
        var store = new ConfigStore(database, logs.Add);
        AppConfig loaded = store.Load();

        Assert.Equal(6, loaded.Panel.Tabs.Count);
        Assert.True(store.Exists);
        Assert.True(File.Exists(legacyPath));
        Assert.False(File.Exists(legacyPath + ".bak"));
        Assert.Equal("{broken", File.ReadAllText(legacyPath));
        Assert.NotEmpty(logs);
    }

    [Fact]
    public void ConfigStore_CorruptDatabaseFile_RecoversWithDefaults()
    {
        Directory.CreateDirectory(_directory);
        string databasePath = Path.Combine(_directory, "keydeck.blite");
        File.WriteAllBytes(databasePath, Encoding.UTF8.GetBytes("not a blite database"));

        var logs = new List<string>();
        using var database = new KeyDeckDatabase(_directory);
        var store = new ConfigStore(database, logs.Add);
        AppConfig loaded = store.Load();

        Assert.Equal(6, loaded.Panel.Tabs.Count);
        Assert.Equal(20, loaded.Panel.Capacity);
        Assert.True(store.Exists);
        Assert.NotEmpty(logs);
        Assert.True(File.Exists(database.CorruptPath));

        using var reopened = new ConfigStore(_directory);
        Assert.Equal(20, reopened.Load().Panel.Capacity);
    }

    [Fact]
    public void KeyDeckDatabase_BacksUpBeforeSchemaUpgrade()
    {
        using (var database = new KeyDeckDatabase(_directory))
        {
            database.AppSettings.Set("probe", "\"kept\"");
            database.AppSettings.Set(KeyDeckDatabase.SchemaVersionKey, "0");
        }

        using (var database = new KeyDeckDatabase(_directory))
        {
            _ = database.Context;
            Assert.True(File.Exists(database.BackupPath));
            Assert.True(new FileInfo(database.BackupPath).Length > 0);
            Assert.Equal("1", database.AppSettings.Get(KeyDeckDatabase.SchemaVersionKey));

            string restoreDirectory = Path.Combine(_directory, "restore");
            Directory.CreateDirectory(restoreDirectory);
            File.Copy(database.BackupPath, Path.Combine(restoreDirectory, "keydeck.blite"));
            using var restored = new KeyDeckDatabase(restoreDirectory);
            Assert.Equal("\"kept\"", restored.AppSettings.Get("probe"));
        }
    }

    [Fact]
    public void Secrets_AreEncryptedWithDpapiAndIsolatedByOwner()
    {
        byte[] protectedBytes = DpapiProtector.Protect(Encoding.UTF8.GetBytes("roundtrip-秘密"));
        Assert.Equal("roundtrip-秘密", Encoding.UTF8.GetString(DpapiProtector.Unprotect(protectedBytes)));

        byte[] tampered = (byte[])protectedBytes.Clone();
        tampered[^1] ^= 0xFF;
        Assert.Throws<CryptographicException>(() => DpapiProtector.Unprotect(tampered));

        const string plaintext = "sk-super-secret-value-1234567890";
        const string scriptSecret = "script-secret-value";
        using (var database = new KeyDeckDatabase(_directory))
        {
            database.Secrets.Write("ai", "default", "apiKey", plaintext);
            database.Secrets.Write("script", "s1", "apiKey", scriptSecret);
            Assert.Equal(plaintext, database.Secrets.Read("ai", "default", "apiKey"));
            Assert.Equal(scriptSecret, database.Secrets.Read("script", "s1", "apiKey"));
            Assert.Null(database.Secrets.Read("ai", "default", "missing"));
            Assert.True(database.Secrets.Exists("ai", "default", "apiKey"));
            Assert.Equal(["apiKey"], database.Secrets.ListNames("ai", "default"));
            database.Secrets.Write("ai", "default", "apiKey", "sk-updated");
            Assert.Equal("sk-updated", database.Secrets.Read("ai", "default", "apiKey"));
        }

        foreach (string path in Directory.GetFiles(_directory))
        {
            string content = Encoding.UTF8.GetString(File.ReadAllBytes(path));
            Assert.DoesNotContain(plaintext, content);
            Assert.DoesNotContain(scriptSecret, content);
            Assert.DoesNotContain("sk-updated", content);
        }

        using (var database = new KeyDeckDatabase(_directory))
        {
            Assert.Equal("sk-updated", database.Secrets.Read("ai", "default", "apiKey"));
            Assert.True(database.Secrets.Delete("ai", "default", "apiKey"));
            Assert.Null(database.Secrets.Read("ai", "default", "apiKey"));
            Assert.False(database.Secrets.Delete("ai", "default", "apiKey"));
        }
    }

    [Fact]
    public void Stores_RoundTripSettingsGroupsScriptsDataAndAi()
    {
        string sessionId;
        using (var database = new KeyDeckDatabase(_directory))
        {
            database.AppSettings.Set("ai.baseUrl", "\"https://api.example.com/v1\"");
            Assert.Equal("\"https://api.example.com/v1\"", database.AppSettings.Get("ai.baseUrl"));
            Assert.Null(database.AppSettings.Get("missing"));
            Assert.True(database.AppSettings.Delete("ai.baseUrl"));
            Assert.Null(database.AppSettings.Get("ai.baseUrl"));

            Assert.Null(database.FeatureGroups.GetEnabled("ai"));
            database.FeatureGroups.SetEnabled("ai", false);
            Assert.False(database.FeatureGroups.GetEnabled("ai"));
            database.FeatureGroups.SetEnabled("ai", true);
            Assert.True(database.FeatureGroups.GetEnabled("ai"));
            Assert.Single(database.FeatureGroups.List());

            var script = new ScriptRecord
            {
                Id = "builtin.clear-recycle-bin",
                Name = "清理回收站",
                Description = "清空回收站",
                FileName = "clear.ahk",
                Source = "FileRecycleEmpty()",
                IsBuiltin = true,
            };
            database.Scripts.Save(script);
            ScriptRecord? loadedScript = database.Scripts.Get(script.Id);
            Assert.NotNull(loadedScript);
            Assert.Equal("清理回收站", loadedScript!.Name);
            Assert.True(loadedScript.IsBuiltin);
            Assert.True(loadedScript.CreatedAt > 0);
            Assert.True(loadedScript.UpdatedAt >= loadedScript.CreatedAt);
            Assert.Single(database.Scripts.List());
            script.Description = "更新";
            database.Scripts.Save(script);
            Assert.Equal("更新", database.Scripts.Get(script.Id)!.Description);

            database.ScriptData.SetJson("s1", "count", "{\"n\":1}");
            database.ScriptData.SetJson("s1", "empty", "null");
            database.ScriptData.SetJson("s2", "count", "{\"n\":2}");
            database.ScriptData.SetJson("s1", "count", "{\"n\":9}");
            Assert.Equal("{\"n\":9}", database.ScriptData.GetJson("s1", "count"));
            Assert.Equal("{\"n\":2}", database.ScriptData.GetJson("s2", "count"));
            Assert.Null(database.ScriptData.GetJson("s1", "missing"));
            Assert.Equal(2, database.ScriptData.List("s1").Count);
            Assert.True(database.ScriptData.Delete("s1", "count"));
            Assert.Null(database.ScriptData.GetJson("s1", "count"));

            sessionId = database.Ai.SaveSession(new AiSessionRecord { Title = "会话一", Model = "gpt-x" });
            Assert.False(string.IsNullOrEmpty(sessionId));
            database.Ai.AddMessage(new AiMessageRecord { SessionId = sessionId, Role = "user", Content = "你好", CreatedAt = 200 });
            database.Ai.AddMessage(new AiMessageRecord { SessionId = sessionId, Role = "assistant", Content = "你好！", CreatedAt = 100 });
            database.Ai.AddMessage(new AiMessageRecord { SessionId = "other", Role = "user", Content = "x", CreatedAt = 50 });
            IReadOnlyList<AiMessageRecord> messages = database.Ai.ListMessages(sessionId);
            Assert.Equal(2, messages.Count);
            Assert.Equal("assistant", messages[0].Role);
            Assert.Equal("user", messages[1].Role);
            Assert.Single(database.Ai.ListSessions());
            Assert.Equal(1, database.ScriptData.DeleteAll("s1"));
            Assert.Empty(database.ScriptData.List("s1"));
        }

        using (var database = new KeyDeckDatabase(_directory))
        {
            ScriptRecord? script = database.Scripts.Get("builtin.clear-recycle-bin");
            Assert.NotNull(script);
            Assert.Equal("更新", script!.Description);
            Assert.Null(database.ScriptData.GetJson("s1", "empty"));
            Assert.Equal("{\"n\":2}", database.ScriptData.GetJson("s2", "count"));
            AiSessionRecord session = Assert.Single(database.Ai.ListSessions());
            Assert.Equal("会话一", session.Title);
            Assert.Equal(2, database.Ai.ListMessages(session.Id).Count);
            Assert.True(database.Ai.DeleteSession(session.Id));
            Assert.Empty(database.Ai.ListMessages(session.Id));
            Assert.Empty(database.Ai.ListSessions());
            Assert.True(database.Scripts.Delete("builtin.clear-recycle-bin"));
            Assert.Null(database.Scripts.Get("builtin.clear-recycle-bin"));
        }
    }

    [Fact]
    public void RecordKeys_Compose_AvoidsDelimiterCollisions()
    {
        Assert.NotEqual(RecordKeys.Compose("a:b", "c"), RecordKeys.Compose("a", "b:c"));
        Assert.Equal(RecordKeys.Compose("脚本", "键"), RecordKeys.Compose("脚本", "键"));
    }
}
