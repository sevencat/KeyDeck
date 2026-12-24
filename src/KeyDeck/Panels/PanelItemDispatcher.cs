using System.Diagnostics;
using AwAUI.Threading;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Features;
using KeyDeck.Scripts;

namespace KeyDeck.Panels;

/// <summary>
/// Launches filled CLaunch cells: App through <see cref="AppLauncher"/>, Feature through
/// <see cref="FeatureRegistry"/> and Script through <see cref="ScriptCatalog"/> (background
/// AutoHotkeySharp execution). Results are reported on the UI dispatcher thread.
/// </summary>
public sealed class PanelItemDispatcher : IPanelItemDispatcher
{
    readonly IPanelTargetCatalog _catalog;
    readonly FeatureRegistry _features;
    readonly ScriptCatalog? _scripts;
    readonly Action _onLaunched;
    readonly Action<string> _onFailed;
    readonly IDispatcher? _dispatcher;

    public PanelItemDispatcher(
        IPanelTargetCatalog catalog,
        FeatureRegistry features,
        ScriptCatalog? scripts,
        Action onLaunched,
        Action<string> onFailed,
        IDispatcher? dispatcher = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _features = features ?? throw new ArgumentNullException(nameof(features));
        _scripts = scripts;
        _onLaunched = onLaunched ?? throw new ArgumentNullException(nameof(onLaunched));
        _onFailed = onFailed ?? throw new ArgumentNullException(nameof(onFailed));
        _dispatcher = dispatcher;
    }

    public void Launch(ShortcutItem item) => LaunchCore(item, runAsAdministrator: false);

    public void LaunchAsAdministrator(ShortcutItem item) => LaunchCore(item, runAsAdministrator: true);

    /// <summary>Builds the start info for an App cell, honoring its default elevation and window state.</summary>
    public static ProcessStartInfo CreateAppStartInfo(ShortcutItem item, bool runAsAdministrator = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        ProcessWindowStyle windowStyle = item.WindowState switch
        {
            PanelWindowState.Maximized => ProcessWindowStyle.Maximized,
            PanelWindowState.Minimized => ProcessWindowStyle.Minimized,
            _ => ProcessWindowStyle.Normal,
        };
        return AppLauncher.CreateStartInfo(
            item.ToAppEntry(),
            runAsAdministrator || item.RunAsAdmin,
            windowStyle);
    }

    void LaunchCore(ShortcutItem item, bool runAsAdministrator)
    {
        if (item is null)
        {
            _onFailed("无效的格子");
            return;
        }

        if (!_catalog.TryResolve(item, out PanelTarget? target, out string? reason) || target is null)
        {
            _onFailed(reason ?? "该项目不可用");
            return;
        }

        string displayName = string.IsNullOrWhiteSpace(item.Name) ? target.Name : item.Name.Trim();
        switch (target.Kind)
        {
            case PanelItemKind.App:
                LaunchApp(item, displayName, runAsAdministrator);
                break;
            case PanelItemKind.Feature:
                _ = ActivateFeatureAsync(target.Id, displayName);
                break;
            case PanelItemKind.Script:
                _ = ExecuteScriptAsync(target.Id, displayName);
                break;
            default:
                _onFailed($"暂不支持启动：{displayName}");
                break;
        }
    }

    void LaunchApp(ShortcutItem item, string displayName, bool runAsAdministrator)
    {
        try
        {
            Process.Start(CreateAppStartInfo(item, runAsAdministrator));
            _onLaunched();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _onFailed($"启动失败：{displayName} — {ex.Message}");
        }
    }

    async Task ActivateFeatureAsync(string featureId, string displayName)
    {
        try
        {
            bool activated = await _features.ActivateAsync(featureId).ConfigureAwait(false);
            RunOnUi(() =>
            {
                if (activated)
                    _onLaunched();
                else
                    _onFailed($"无法打开：{displayName}（相关功能分组已关闭）");
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => _onFailed($"打开失败：{displayName} — {ex.Message}"));
        }
    }

    async Task ExecuteScriptAsync(string scriptId, string displayName)
    {
        try
        {
            if (_scripts is null)
            {
                RunOnUi(() => _onFailed($"脚本执行失败：{displayName} — 脚本目录不可用"));
                return;
            }

            await _scripts.ExecuteAsync(scriptId).ConfigureAwait(false);
            RunOnUi(_onLaunched);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => _onFailed($"脚本执行失败：{displayName} — {ex.Message}"));
        }
    }

    void RunOnUi(Action action)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(action);
        else
            action();
    }
}
