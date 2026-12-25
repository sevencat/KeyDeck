using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class SearchQueryParserTests
{
    static FeatureRegistry CreateRegistry(params (string Name, string[] Keywords)[] scripts)
    {
        var registry = new FeatureRegistry();
        registry.RegisterGroup(new FunctionGroup { Id = "scripts", Name = "脚本", SortOrder = 1 });
        for (int i = 0; i < scripts.Length; i++)
        {
            (string name, string[] keywords) = scripts[i];
            registry.RegisterFeature(new BuiltinFeature
            {
                Id = $"script.{i}",
                GroupId = "scripts",
                Name = name,
                Keywords = keywords,
                SearchEntry = true,
                SearchKind = SearchResultKind.Script,
            });
        }
        return registry;
    }

    [Fact]
    public void TryExtractScriptArguments_SplitsScriptNameAndTrailingArguments()
    {
        IReadOnlyList<BuiltinFeature> features = CreateRegistry(
            ("gs", ["gs", "脚本"]),
            ("gsai", ["gsai", "脚本"])).GetEnabledSearchFeatures();

        Assert.True(SearchQueryParser.TryExtractScriptArguments("gs 测试", features, out string head, out IReadOnlyList<string> args));
        Assert.Equal("gs", head);
        Assert.Equal(["测试"], args);

        Assert.True(SearchQueryParser.TryExtractScriptArguments("gsai  测试  更多", features, out head, out args));
        Assert.Equal("gsai", head);
        Assert.Equal(["测试", "更多"], args);

        Assert.True(SearchQueryParser.TryExtractScriptArguments("gs \"hello world\" \"a\"\"b\"", features, out head, out args));
        Assert.Equal("gs", head);
        Assert.Equal(["hello world", "a\"b"], args);

        Assert.False(SearchQueryParser.TryExtractScriptArguments("gs", features, out _, out _));
        Assert.False(SearchQueryParser.TryExtractScriptArguments("gs    ", features, out _, out _));
        Assert.False(SearchQueryParser.TryExtractScriptArguments("清理 测试", features, out _, out _));
        Assert.False(SearchQueryParser.TryExtractScriptArguments("设置 测试", features, out _, out _));
        Assert.False(SearchQueryParser.TryExtractScriptArguments("", features, out _, out _));
    }

    [Fact]
    public void TryExtractScriptArguments_SupportsMultiWordNamesAndKeywords()
    {
        IReadOnlyList<BuiltinFeature> features = CreateRegistry(
            ("Google Search", ["Google Search", "gs", "脚本"])).GetEnabledSearchFeatures();

        Assert.True(SearchQueryParser.TryExtractScriptArguments("Google Search 测试", features, out string head, out IReadOnlyList<string> args));
        Assert.Equal("Google Search", head);
        Assert.Equal(["测试"], args);

        Assert.True(SearchQueryParser.TryExtractScriptArguments("GS 测试", features, out head, out args));
        Assert.Equal("GS", head);
        Assert.Equal(["测试"], args);
    }

    [Fact]
    public void SplitArguments_HandlesQuotesAndWhitespace()
    {
        Assert.Empty(SearchQueryParser.SplitArguments(null));
        Assert.Empty(SearchQueryParser.SplitArguments("   "));
        Assert.Equal(["a", "b c", "d"], SearchQueryParser.SplitArguments(" a  \"b c\"\td "));
        Assert.Equal(["", "x"], SearchQueryParser.SplitArguments("\"\" x"));
        Assert.Equal(["unterminated token"], SearchQueryParser.SplitArguments("\"unterminated token"));
    }

    [Fact]
    public async Task ActivateAsync_PassesArgumentsToFeatureContext()
    {
        var registry = new FeatureRegistry();
        registry.RegisterGroup(new FunctionGroup { Id = "scripts", Name = "脚本", SortOrder = 1 });
        IReadOnlyList<string>? received = null;
        registry.RegisterFeature(new BuiltinFeature
        {
            Id = "script.demo",
            GroupId = "scripts",
            Name = "gs",
            SearchEntry = true,
            SearchKind = SearchResultKind.Script,
            Activate = context =>
            {
                received = context.Arguments;
                return Task.CompletedTask;
            },
        });

        Assert.True(await registry.ActivateAsync("script.demo", ["测试", "two"]));
        Assert.Equal(["测试", "two"], received);

        Assert.True(await registry.ActivateAsync("script.demo"));
        Assert.Empty(received!);
    }
}
