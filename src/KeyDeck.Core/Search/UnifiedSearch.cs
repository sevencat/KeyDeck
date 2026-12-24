using KeyDeck.Core.Apps;
using KeyDeck.Core.Features;

namespace KeyDeck.Core.Search;

/// <summary>
/// Mixes applications and built-in features into one ranked result list using the existing
/// <see cref="StringMatcher"/> / <see cref="AppSearch"/> scoring rules.
/// </summary>
public static class UnifiedSearch
{
    public static IReadOnlyList<SearchResultItem> Search(
        IReadOnlyList<AppEntry> apps,
        IReadOnlyList<BuiltinFeature> features,
        string query,
        Func<string, string?>? groupNameOf = null,
        SearchPrecisionScore precision = SearchPrecisionScore.Regular)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        var items = new List<(SearchResultItem Item, int Order)>();
        int order = 0;

        if (apps is { Count: > 0 })
        {
            foreach (AppSearchHit hit in AppSearch.Search(apps, query, precision))
            {
                SearchResultItem item = SearchResultItem.ForApp(hit.Entry, hit.Score, hit.MatchedText, hit.MatchIndexes);
                items.Add((item, order++));
            }
        }

        if (features is { Count: > 0 })
        {
            var matcher = new StringMatcher { SearchPrecision = precision };
            foreach (BuiltinFeature feature in features)
            {
                if (feature is null)
                    continue;
                if (!TryMatchFeature(feature, query, matcher, out MatchResult? match, out string matchedText) || match is null)
                    continue;

                var item = new SearchResultItem
                {
                    Kind = feature.SearchKind,
                    Title = feature.Name,
                    Subtitle = FeatureSubtitle(feature, groupNameOf),
                    Score = match.Score,
                    MatchedText = matchedText,
                    MatchIndexes = match.MatchData,
                    Feature = feature,
                    ItemId = feature.Id,
                };
                items.Add((item, order++));
            }
        }

        return items
            .OrderByDescending(entry => entry.Item.Score)
            .ThenBy(entry => entry.Order)
            .Select(entry => entry.Item)
            .ToArray();
    }

    static bool TryMatchFeature(
        BuiltinFeature feature,
        string query,
        StringMatcher matcher,
        out MatchResult? best,
        out string matchedText)
    {
        MatchResult? bestMatch = null;
        string bestText = string.Empty;
        Consider(feature.Name);
        if (feature.Keywords is not null)
        {
            foreach (string keyword in feature.Keywords)
                Consider(keyword);
        }
        Consider(feature.Description);
        best = bestMatch;
        matchedText = bestText;
        return bestMatch is not null;

        void Consider(string? candidate)
        {
            if (string.IsNullOrEmpty(candidate))
                return;
            MatchResult result = matcher.FuzzyMatch(query, candidate);
            if (!result.Success || result.Score <= 0)
                return;
            if (bestMatch is null || result.RawScore > bestMatch.RawScore)
            {
                bestMatch = result;
                bestText = candidate;
            }
        }
    }

    static string FeatureSubtitle(BuiltinFeature feature, Func<string, string?>? groupNameOf)
    {
        string? groupName = groupNameOf?.Invoke(feature.GroupId);
        if (!string.IsNullOrWhiteSpace(groupName) && !string.IsNullOrWhiteSpace(feature.Description))
            return $"{groupName} · {feature.Description}";
        if (!string.IsNullOrWhiteSpace(feature.Description))
            return feature.Description;
        return groupName ?? string.Empty;
    }
}
