using KeyDeck.Core.Apps;

namespace KeyDeck.Core.Search;

public sealed record AppSearchHit(
    AppEntry Entry,
    int Score,
    int RawScore,
    string MatchedText,
    IReadOnlyList<int> MatchIndexes);

public static class AppSearch
{
    public static IReadOnlyList<AppSearchHit> Search(
        IReadOnlyList<AppEntry> entries,
        string query,
        SearchPrecisionScore precision = SearchPrecisionScore.Regular)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0 || string.IsNullOrWhiteSpace(query))
            return [];

        var matcher = new StringMatcher { SearchPrecision = precision };
        var hits = new List<(AppSearchHit Hit, int Index)>();

        for (int i = 0; i < entries.Count; i++)
        {
            AppEntry? entry = entries[i];
            if (entry is null) continue;

            AppSearchHit? hit = MatchEntry(entry, query, matcher);
            if (hit is not null)
                hits.Add((hit, i));
        }

        return hits
            .OrderByDescending(x => x.Hit.Score)
            .ThenBy(x => x.Index)
            .Select(x => x.Hit)
            .ToArray();
    }

    static AppSearchHit? MatchEntry(AppEntry entry, string query, StringMatcher matcher)
    {
        AppSearchHit? best = MatchCandidate(entry, query, matcher, entry.Name);
        if (string.IsNullOrEmpty(entry.Name)) best = null;

        string executableName = Path.GetFileNameWithoutExtension(entry.ExecutablePath);
        if (!string.IsNullOrEmpty(executableName) &&
            !string.Equals(executableName, entry.Name, StringComparison.OrdinalIgnoreCase))
        {
            AppSearchHit? executableHit = MatchCandidate(entry, query, matcher, executableName);
            if (executableHit is not null && (best is null || executableHit.RawScore > best.RawScore))
                best = executableHit;
        }

        return best;
    }

    static AppSearchHit? MatchCandidate(AppEntry entry, string query, StringMatcher matcher, string candidate)
    {
        if (string.IsNullOrEmpty(candidate)) return null;

        MatchResult result = matcher.FuzzyMatch(query, candidate);
        if (!result.Success || result.Score <= 0) return null;

        return new AppSearchHit(entry, result.Score, result.RawScore, candidate, result.MatchData);
    }
}
