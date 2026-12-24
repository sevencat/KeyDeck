using KeyDeck.Core.Configuration;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Scripts;
using KeyDeck.Storage.Records;

namespace KeyDeck.Panels;

/// <summary>
/// Bridges the feature registry and script catalog to the right-side CLaunch panel:
/// lists selectable targets for enabled groups and resolves Feature/Script cell references.
/// </summary>
public sealed class PanelTargetCatalog : IPanelTargetCatalog
{
    readonly FeatureRegistry _features;
    readonly ScriptCatalog? _scripts;

    public PanelTargetCatalog(FeatureRegistry features, ScriptCatalog? scripts = null)
    {
        _features = features ?? throw new ArgumentNullException(nameof(features));
        _scripts = scripts;
    }

    public IReadOnlyList<PanelTarget> ListTargets()
    {
        var targets = new List<PanelTarget>();
        foreach (FunctionGroup group in _features.Groups)
        {
            if (!_features.IsGroupEnabled(group.Id))
                continue;
            if (string.Equals(group.Id, KeyDeckFeatures.ScriptsGroupId, StringComparison.Ordinal))
                continue;

            foreach (BuiltinFeature feature in _features.GetFeatures(group.Id))
            {
                if (feature.Activate is null || feature.SearchKind == SearchResultKind.Script)
                    continue;
                targets.Add(CreateFeatureTarget(feature, group));
            }
        }

        if (_scripts is not null && _features.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId))
        {
            foreach (ScriptRecord record in _scripts.ListScripts())
            {
                if (!record.Enabled)
                    continue;
                if (!_features.TryGetFeature(record.Id, out BuiltinFeature? feature) || feature is null)
                    continue;
                if (feature.SearchKind != SearchResultKind.Script || !_features.IsFeatureEnabled(feature))
                    continue;
                targets.Add(CreateScriptTarget(record, feature));
            }
        }

        return targets;
    }

    public bool TryResolve(ShortcutItem item, out PanelTarget? target, out string? reason)
    {
        target = null;
        reason = null;
        if (item is null)
        {
            reason = "无效的格子";
            return false;
        }

        switch (item.Kind)
        {
            case PanelItemKind.App:
                if (string.IsNullOrWhiteSpace(item.TargetPath))
                {
                    reason = "缺少目标路径";
                    return false;
                }
                target = new PanelTarget(
                    PanelItemKind.App,
                    item.TargetPath,
                    string.IsNullOrWhiteSpace(item.Name)
                        ? ShortcutItemFactory.NameFromPath(item.TargetPath, Directory.Exists(item.TargetPath))
                        : item.Name.Trim(),
                    item.TargetPath,
                    null,
                    null,
                    true);
                return true;

            case PanelItemKind.Feature:
                return TryResolveFeature(item, out target, out reason);

            case PanelItemKind.Script:
                return TryResolveScript(item, out target, out reason);

            default:
                reason = "未知的项目类型";
                return false;
        }
    }

    bool TryResolveFeature(ShortcutItem item, out PanelTarget? target, out string? reason)
    {
        target = null;
        reason = null;
        if (string.IsNullOrWhiteSpace(item.TargetId))
        {
            reason = "功能标识为空";
            return false;
        }
        if (!_features.TryGetFeature(item.TargetId, out BuiltinFeature? feature) || feature is null)
        {
            reason = "功能不存在或已移除";
            return false;
        }
        if (!_features.TryGetGroup(feature.GroupId, out FunctionGroup? group) || group is null)
        {
            reason = "功能分组不存在";
            return false;
        }
        if (!_features.IsGroupEnabled(feature.GroupId))
        {
            reason = $"功能分组「{group.Name}」已关闭";
            return false;
        }
        if (feature.Activate is null)
        {
            reason = "该功能不可启动";
            return false;
        }

        target = CreateFeatureTarget(feature, group);
        return true;
    }

    bool TryResolveScript(ShortcutItem item, out PanelTarget? target, out string? reason)
    {
        target = null;
        reason = null;
        if (string.IsNullOrWhiteSpace(item.TargetId))
        {
            reason = "脚本标识为空";
            return false;
        }
        if (!_features.IsGroupEnabled(KeyDeckFeatures.ScriptsGroupId))
        {
            reason = "脚本分组已关闭";
            return false;
        }
        if (_scripts is null)
        {
            reason = "脚本目录不可用";
            return false;
        }

        ScriptRecord? record = _scripts.GetScript(item.TargetId);
        if (record is null)
        {
            reason = "脚本不存在或已删除";
            return false;
        }
        if (!record.Enabled)
        {
            reason = "脚本已停用";
            return false;
        }
        if (!_features.TryGetFeature(item.TargetId, out BuiltinFeature? feature) || feature is null)
        {
            reason = "脚本文件不存在";
            return false;
        }

        target = CreateScriptTarget(record, feature);
        return true;
    }

    static PanelTarget CreateFeatureTarget(BuiltinFeature feature, FunctionGroup group)
    {
        string glyph = string.IsNullOrWhiteSpace(feature.Icon)
            ? InitialOf(feature.Name)
            : feature.Icon;
        return new PanelTarget(
            PanelItemKind.Feature,
            feature.Id,
            feature.Name,
            feature.Description,
            group.Name,
            glyph,
            true,
            feature.Keywords);
    }

    static PanelTarget CreateScriptTarget(ScriptRecord record, BuiltinFeature feature)
    {
        string name = string.IsNullOrWhiteSpace(record.Name) ? record.Id : record.Name;
        string glyph = string.IsNullOrWhiteSpace(feature.Icon) ? InitialOf(name) : feature.Icon;
        return new PanelTarget(
            PanelItemKind.Script,
            record.Id,
            name,
            record.Description,
            "脚本",
            glyph,
            record.Enabled,
            feature.Keywords);
    }

    static string InitialOf(string name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 0 ? trimmed[..1] : "?";
    }
}
