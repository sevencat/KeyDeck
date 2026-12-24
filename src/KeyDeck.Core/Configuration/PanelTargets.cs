using System.Text.Json;
using System.Text.Json.Serialization;
using KeyDeck.Core.Search;

namespace KeyDeck.Core.Configuration;

[JsonConverter(typeof(PanelItemKindJsonConverter))]
public enum PanelItemKind
{
    App,
    Feature,
    Script,
}

/// <summary>
/// Reads/writes <see cref="PanelItemKind"/> as a string; missing or unknown values fall back
/// to <see cref="PanelItemKind.App"/> so old panels.json files stay loadable.
/// </summary>
public sealed class PanelItemKindJsonConverter : JsonConverter<PanelItemKind>
{
    public override PanelItemKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string? value = reader.GetString();
            if (!string.IsNullOrWhiteSpace(value) &&
                Enum.TryParse(value, ignoreCase: true, out PanelItemKind kind) &&
                Enum.IsDefined(kind))
            {
                return kind;
            }
            return PanelItemKind.App;
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int number) &&
            Enum.IsDefined(typeof(PanelItemKind), number))
        {
            return (PanelItemKind)number;
        }

        return PanelItemKind.App;
    }

    public override void Write(Utf8JsonWriter writer, PanelItemKind value, JsonSerializerOptions options)
    {
        string text = Enum.IsDefined(value) ? value.ToString() : nameof(PanelItemKind.App);
        writer.WriteStringValue(text);
    }
}

[JsonConverter(typeof(PanelWindowStateJsonConverter))]
public enum PanelWindowState
{
    Normal,
    Maximized,
    Minimized,
}

/// <summary>
/// Reads/writes <see cref="PanelWindowState"/> as a string; missing or unknown values fall back
/// to <see cref="PanelWindowState.Normal"/>.
/// </summary>
public sealed class PanelWindowStateJsonConverter : JsonConverter<PanelWindowState>
{
    public override PanelWindowState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string? value = reader.GetString();
            if (!string.IsNullOrWhiteSpace(value) &&
                Enum.TryParse(value, ignoreCase: true, out PanelWindowState state) &&
                Enum.IsDefined(state))
            {
                return state;
            }
            return PanelWindowState.Normal;
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int number) &&
            Enum.IsDefined(typeof(PanelWindowState), number))
        {
            return (PanelWindowState)number;
        }

        return PanelWindowState.Normal;
    }

    public override void Write(Utf8JsonWriter writer, PanelWindowState value, JsonSerializerOptions options)
    {
        string text = Enum.IsDefined(value) ? value.ToString() : nameof(PanelWindowState.Normal);
        writer.WriteStringValue(text);
    }
}

/// <summary>Resolved panel target shown by the selector and used for Feature/Script cells.</summary>
public sealed record PanelTarget(
    PanelItemKind Kind,
    string Id,
    string Name,
    string? Description,
    string? GroupName,
    string? Glyph,
    bool Enabled,
    IReadOnlyList<string>? Keywords = null);

/// <summary>Supplies selectable built-in features/scripts and resolves existing panel references.</summary>
public interface IPanelTargetCatalog
{
    /// <summary>Only enabled groups' features plus available scripts, ordered for the selector.</summary>
    IReadOnlyList<PanelTarget> ListTargets();

    bool TryResolve(ShortcutItem item, out PanelTarget? target, out string? reason);
}

/// <summary>Launches a filled panel cell (left click and digit shortcuts share this path).</summary>
public interface IPanelItemDispatcher
{
    void Launch(ShortcutItem item);

    /// <summary>Launches the cell elevated ("使用管理员启动"); App cells only.</summary>
    void LaunchAsAdministrator(ShortcutItem item);
}

/// <summary>Filters selector targets by name/description/group/keywords using app-search scoring.</summary>
public static class PanelTargetFilter
{
    public static IReadOnlyList<PanelTarget> Filter(
        IReadOnlyList<PanelTarget> targets,
        string? query,
        SearchPrecisionScore precision = SearchPrecisionScore.Regular)
    {
        ArgumentNullException.ThrowIfNull(targets);
        if (string.IsNullOrWhiteSpace(query))
            return targets;

        var matcher = new StringMatcher { SearchPrecision = precision };
        var scored = new List<(PanelTarget Target, int Score, int Order)>();
        int order = 0;
        foreach (PanelTarget target in targets)
        {
            if (target is null)
                continue;
            int best = 0;
            Consider(target.Name);
            Consider(target.Description);
            Consider(target.GroupName);
            if (target.Keywords is not null)
            {
                foreach (string keyword in target.Keywords)
                    Consider(keyword);
            }
            if (best > 0)
                scored.Add((target, best, order));
            order++;

            void Consider(string? candidate)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    return;
                MatchResult result = matcher.FuzzyMatch(query, candidate);
                if (result.Success && result.Score > best)
                    best = result.Score;
            }
        }

        return scored
            .OrderByDescending(entry => entry.Score)
            .ThenBy(entry => entry.Order)
            .Select(entry => entry.Target)
            .ToArray();
    }
}
