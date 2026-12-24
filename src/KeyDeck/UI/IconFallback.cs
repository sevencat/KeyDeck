namespace KeyDeck.UI;

internal static class IconFallback
{
    static readonly string[] s_colors =
    [
        "#3b5bdb", "#2b8a3e", "#a61e4d", "#d9480f", "#5f3dc4", "#0b7285", "#862e9c", "#2f9e44",
    ];

    public static string InitialOf(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "?";
        string trimmed = title.TrimStart();
        return char.ToUpperInvariant(trimmed[0]).ToString();
    }

    public static string ColorFor(string? title)
    {
        uint hash = 2166136261;
        if (!string.IsNullOrEmpty(title))
        {
            foreach (char c in title)
            {
                hash ^= c;
                hash *= 16777619;
            }
        }
        return s_colors[(int)(hash % (uint)s_colors.Length)];
    }
}
