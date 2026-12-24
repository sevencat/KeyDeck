using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using AHK;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Panels;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class PanelTargetAndDispatcherTests : IDisposable
{
    readonly string _databaseDirectory;

    public PanelTargetAndDispatcherTests()
    {
        _databaseDirectory = Path.Combine(Path.GetTempPath(), "KeyDeckPanelTests_" + Guid.NewGuid().ToString("N"));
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
    public void Catalog_ListsEnabledTargetsAndResolvesFeatureScriptAndAppReferences()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        var catalog = new ScriptCatalog(database, registry, (_, _) =>
            Task.FromResult(new ScriptResult(0, null, TimeSpan.Zero)));
        catalog.Refresh();
        Directory.CreateDirectory(catalog.UserScriptsDirectory);
        File.WriteAllText(
            Path.Combine(catalog.UserScriptsDirectory, "hello.ahk"),
            "; 示例脚本\nreturn \"hi\"",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        catalog.Refresh();
        ScriptRecord userScript = Assert.Single(database.Scripts.List(), record => !record.IsBuiltin);
        var targetCatalog = new PanelTargetCatalog(registry, catalog);

        IReadOnlyList<PanelTarget> targets = targetCatalog.ListTargets();
        Assert.Contains(targets, target =>
            target.Kind == PanelItemKind.Feature
            && target.Id == KeyDeckFeatures.SettingsFeatureId
            && target.Name == "设置"
            && target.GroupName == "核心"
            && target.Glyph == "设");
        Assert.Contains(targets, target =>
            target.Kind == PanelItemKind.Feature
            && target.Id == "builtin.ai"
            && target.GroupName == "AI 问答");
        Assert.Contains(targets, target =>
            target.Kind == PanelItemKind.Script
            && target.Id == ScriptCatalog.ClearRecycleBinId
            && target.Name == "清理回收站"
            && target.Glyph == "清");
        Assert.Contains(targets, target =>
            target.Kind == PanelItemKind.Script
            && target.Id == userScript.Id
            && target.Name == "hello");
        Assert.DoesNotContain(targets, target => target.Id == KeyDeckFeatures.SearchFeatureId || target.Id == KeyDeckFeatures.CLaunchFeatureId);

        var featureItem = new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = KeyDeckFeatures.SettingsFeatureId };
        Assert.True(targetCatalog.TryResolve(featureItem, out PanelTarget? featureTarget, out string? featureReason));
        Assert.Null(featureReason);
        Assert.Equal(PanelItemKind.Feature, featureTarget!.Kind);
        Assert.Equal("设置", featureTarget.Name);

        var scriptItem = new ShortcutItem { Kind = PanelItemKind.Script, TargetId = userScript.Id };
        Assert.True(targetCatalog.TryResolve(scriptItem, out PanelTarget? scriptTarget, out string? scriptReason));
        Assert.Null(scriptReason);
        Assert.Equal("hello", scriptTarget!.Name);
        Assert.Equal("脚本", scriptTarget.GroupName);

        Assert.True(targetCatalog.TryResolve(
            new ShortcutItem { Name = "Demo", TargetPath = @"C:\Apps\demo.exe" },
            out PanelTarget? appTarget,
            out _));
        Assert.Equal(PanelItemKind.App, appTarget!.Kind);

        Assert.False(targetCatalog.TryResolve(new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = "missing" }, out _, out string? missingReason));
        Assert.Contains("不存在", missingReason);
        Assert.False(targetCatalog.TryResolve(new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = "  " }, out _, out string? blankReason));
        Assert.Contains("标识", blankReason);
        Assert.False(targetCatalog.TryResolve(new ShortcutItem { Kind = PanelItemKind.Script, TargetId = "missing" }, out _, out string? missingScriptReason));
        Assert.Contains("不存在", missingScriptReason);

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, false);
        Assert.DoesNotContain(targetCatalog.ListTargets(), target => target.Id == "builtin.ai");
        Assert.False(targetCatalog.TryResolve(
            new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = "builtin.ai" },
            out _,
            out string? aiReason));
        Assert.Contains("关闭", aiReason);

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false);
        Assert.DoesNotContain(targetCatalog.ListTargets(), target => target.Kind == PanelItemKind.Script);
        Assert.False(targetCatalog.TryResolve(scriptItem, out _, out string? scriptsReason));
        Assert.Contains("关闭", scriptsReason);

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, true);
        File.Delete(Path.Combine(catalog.UserScriptsDirectory, "hello.ahk"));
        catalog.Refresh();
        Assert.DoesNotContain(targetCatalog.ListTargets(), target => target.Id == userScript.Id);
        Assert.False(targetCatalog.TryResolve(scriptItem, out _, out string? missingFileReason));
        Assert.Contains("脚本文件不存在", missingFileReason);
        Assert.NotNull(database.Scripts.Get(userScript.Id));
    }

    [Fact]
    public async Task Dispatcher_LaunchesFeatureAndScriptAndReportsUnavailableTargets()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry(database.FeatureGroups);
        int featureLaunched = 0;
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "builtin.test-action",
            GroupId = KeyDeckFeatures.AiGroupId,
            Name = "测试动作",
            Description = "用于分派测试",
            Icon = "测",
            SearchEntry = true,
            SearchKind = SearchResultKind.Ai,
            Activate = _ =>
            {
                Interlocked.Increment(ref featureLaunched);
                return Task.CompletedTask;
            },
        });
        int scriptExecuted = 0;
        var catalog = new ScriptCatalog(database, registry, (record, _) =>
        {
            if (record.Id == ScriptCatalog.ClearRecycleBinId)
                Interlocked.Increment(ref scriptExecuted);
            return Task.FromResult(new ScriptResult(0, null, TimeSpan.Zero));
        });
        catalog.Refresh();
        var targetCatalog = new PanelTargetCatalog(registry, catalog);

        int successes = 0;
        var failures = new ConcurrentQueue<string>();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcher = new PanelItemDispatcher(
            targetCatalog,
            registry,
            catalog,
            () =>
            {
                Interlocked.Increment(ref successes);
                completion.TrySetResult();
            },
            message =>
            {
                failures.Enqueue(message);
                completion.TrySetResult();
            });

        dispatcher.Launch(new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = "builtin.test-action" });
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, featureLaunched);
        Assert.Equal(1, successes);

        completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Launch(new ShortcutItem { Kind = PanelItemKind.Script, TargetId = ScriptCatalog.ClearRecycleBinId });
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, scriptExecuted);
        Assert.Equal(2, successes);

        dispatcher.Launch(new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = "missing" });
        Assert.Contains("不存在", Assert.Single(failures));

        registry.SetGroupEnabled(KeyDeckFeatures.ScriptsGroupId, false);
        dispatcher.Launch(new ShortcutItem { Kind = PanelItemKind.Script, TargetId = ScriptCatalog.ClearRecycleBinId });
        Assert.Equal(2, failures.Count);
        Assert.Contains("脚本分组已关闭", failures.ElementAt(1));

        string missingExe = Path.Combine(_databaseDirectory, "missing.exe");
        dispatcher.Launch(new ShortcutItem { Name = "Missing", TargetPath = missingExe });
        Assert.Equal(3, failures.Count);
        Assert.Contains("启动失败", failures.ElementAt(2));

        Assert.DoesNotContain(failures, message => string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void Dispatcher_CreateAppStartInfo_HonorsDefaultElevationAndWindowState()
    {
        var normal = new ShortcutItem
        {
            Name = "Demo",
            TargetPath = @"C:\Apps\demo.exe",
        };
        ProcessStartInfo plain = PanelItemDispatcher.CreateAppStartInfo(normal);
        Assert.Equal(@"C:\Apps\demo.exe", plain.FileName);
        Assert.Equal(string.Empty, plain.Verb);
        Assert.Equal(ProcessWindowStyle.Normal, plain.WindowStyle);
        Assert.True(plain.UseShellExecute);

        ProcessStartInfo forced = PanelItemDispatcher.CreateAppStartInfo(normal, runAsAdministrator: true);
        Assert.Equal("runas", forced.Verb);
        Assert.Equal(ProcessWindowStyle.Normal, forced.WindowStyle);

        var admin = new ShortcutItem
        {
            Name = "Admin",
            TargetPath = @"C:\Apps\admin.exe",
            Arguments = "--elevated",
            WorkingDirectory = @"C:\Apps",
            RunAsAdmin = true,
            WindowState = PanelWindowState.Maximized,
        };
        ProcessStartInfo elevated = PanelItemDispatcher.CreateAppStartInfo(admin);
        Assert.Equal(@"C:\Apps\admin.exe", elevated.FileName);
        Assert.Equal("--elevated", elevated.Arguments);
        Assert.Equal(@"C:\Apps", elevated.WorkingDirectory);
        Assert.Equal("runas", elevated.Verb);
        Assert.Equal(ProcessWindowStyle.Maximized, elevated.WindowStyle);

        var minimized = new ShortcutItem
        {
            Name = "Min",
            TargetPath = @"C:\Apps\min.exe",
            WindowState = PanelWindowState.Minimized,
        };
        ProcessStartInfo minInfo = PanelItemDispatcher.CreateAppStartInfo(minimized);
        Assert.Equal(string.Empty, minInfo.Verb);
        Assert.Equal(ProcessWindowStyle.Minimized, minInfo.WindowStyle);
    }
}
