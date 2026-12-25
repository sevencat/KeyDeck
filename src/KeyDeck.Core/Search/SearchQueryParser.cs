using System.Text;
using KeyDeck.Core.Features;

namespace KeyDeck.Core.Search;

/// <summary>
/// Splits a launcher query into a script search head plus trailing arguments and tokenizes
/// argument text with double-quote grouping for scripts' <c>A_Args</c>.
/// </summary>
public static class SearchQueryParser
{
    /// <summary>
    /// When <paramref name="query"/> is "&lt;script name or keyword&gt; &lt;arguments…&gt;",
    /// returns the longest matching script prefix as <paramref name="searchText"/> and the
    /// remaining whitespace-separated tokens as <paramref name="arguments"/>.
    /// </summary>
    public static bool TryExtractScriptArguments(
        string? query,
        IReadOnlyList<BuiltinFeature>? features,
        out string searchText,
        out IReadOnlyList<string> arguments)
    {
        searchText = string.Empty;
        arguments = [];
        if (string.IsNullOrWhiteSpace(query) || features is not { Count: > 0 })
            return false;
        string trimmed = query.Trim();

        // Try every whitespace boundary from right to left so multi-word script names work too.
        int index = trimmed.Length;
        while (index > 0)
        {
            int wsStart = index;
            while (wsStart > 0 && !char.IsWhiteSpace(trimmed[wsStart - 1]))
                wsStart--;
            if (wsStart == 0)
                break;

            int headEnd = wsStart - 1;
            while (headEnd > 0 && char.IsWhiteSpace(trimmed[headEnd - 1]))
                headEnd--;
            int restStart = wsStart;
            while (restStart < trimmed.Length && char.IsWhiteSpace(trimmed[restStart]))
                restStart++;
            index = headEnd;

            if (headEnd == 0 || restStart >= trimmed.Length)
                continue;

            string head = trimmed[..headEnd];
            if (!MatchesScript(head, features))
                continue;

            IReadOnlyList<string> parsed = SplitArguments(trimmed[restStart..]);
            if (parsed.Count == 0)
                continue;

            searchText = head;
            arguments = parsed;
            return true;
        }

        return false;
    }

    static bool MatchesScript(string head, IReadOnlyList<BuiltinFeature> features)
    {
        foreach (BuiltinFeature feature in features)
        {
            if (feature is null || feature.SearchKind != SearchResultKind.Script)
                continue;
            if (string.Equals(feature.Name, head, StringComparison.OrdinalIgnoreCase))
                return true;
            if (feature.Keywords is null)
                continue;
            foreach (string keyword in feature.Keywords)
            {
                // "脚本" is a generic tag shared by every script, not a script name.
                if (string.IsNullOrWhiteSpace(keyword) || string.Equals(keyword, "脚本", StringComparison.Ordinal))
                    continue;
                if (string.Equals(keyword, head, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Tokenizes command-line style text on whitespace; double-quoted spans keep inner spaces
    /// and <c>""</c> inside quotes yields a literal quote. Empty tokens are dropped.
    /// </summary>
    public static IReadOnlyList<string> SplitArguments(string? text)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
            return result;

        var current = new StringBuilder();
        bool inQuotes = false;
        bool hasToken = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
                hasToken = true;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (hasToken)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }
                continue;
            }

            current.Append(c);
            hasToken = true;
        }

        if (hasToken)
            result.Add(current.ToString());
        return result;
    }
}
