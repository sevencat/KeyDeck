namespace KeyDeck.Core.Search;

public enum SearchResultKind
{
    App,
    Feature,
    Script,
    Ai,
}

public static class SearchResultKinds
{
    public static string BadgeOf(SearchResultKind kind) => kind switch
    {
        SearchResultKind.App => "应用",
        SearchResultKind.Feature => "功能",
        SearchResultKind.Script => "脚本",
        SearchResultKind.Ai => "AI",
        _ => "应用",
    };

    public static string CssClassOf(SearchResultKind kind) => kind switch
    {
        SearchResultKind.App => "app",
        SearchResultKind.Feature => "feature",
        SearchResultKind.Script => "script",
        SearchResultKind.Ai => "ai",
        _ => "app",
    };
}
