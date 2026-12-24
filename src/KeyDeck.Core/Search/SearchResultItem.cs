using KeyDeck.Core.Apps;
using KeyDeck.Core.Features;

namespace KeyDeck.Core.Search;

/// <summary>A unified left-search result (application, built-in feature, script or AI entry).</summary>
public sealed class SearchResultItem
{
    public required SearchResultKind Kind { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Subtitle { get; init; } = string.Empty;

    public int Score { get; init; }

    public string MatchedText { get; init; } = string.Empty;

    public IReadOnlyList<int> MatchIndexes { get; init; } = [];

    public AppEntry? App { get; init; }

    public BuiltinFeature? Feature { get; init; }

    public string? ItemId { get; init; }

    public string Badge => SearchResultKinds.BadgeOf(Kind);

    public static SearchResultItem ForApp(AppEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new SearchResultItem
        {
            Kind = SearchResultKind.App,
            Title = entry.Name,
            Subtitle = AppSubtitle(entry),
            App = entry,
            ItemId = entry.SourcePath,
        };
    }

    public static SearchResultItem ForApp(
        AppEntry entry,
        int score,
        string matchedText,
        IReadOnlyList<int>? matchIndexes)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new SearchResultItem
        {
            Kind = SearchResultKind.App,
            Title = entry.Name,
            Subtitle = AppSubtitle(entry),
            Score = score,
            MatchedText = matchedText,
            MatchIndexes = matchIndexes ?? [],
            App = entry,
            ItemId = entry.SourcePath,
        };
    }

    static string AppSubtitle(AppEntry entry)
    {
        string path = !string.IsNullOrEmpty(entry.TargetPath) ? entry.TargetPath! : entry.SourcePath;
        return Path.GetDirectoryName(path) ?? string.Empty;
    }
}
