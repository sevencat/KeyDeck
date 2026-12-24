using KeyDeck.Core.Apps;
using KeyDeck.Core.Search;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class AppSearchTests
{
    static AppEntry Entry(string name, string? target = null) => new()
    {
        Name = name,
        SourcePath = $@"C:\Start Menu\{name}.lnk",
        TargetPath = target ?? $@"C:\Apps\{name}\{name}.exe",
    };

    [Fact]
    public void Search_RanksAcronymMatchFirst()
    {
        AppEntry[] entries =
        [
            Entry("Windows Terminal"),
            Entry("Visual Studio Code"),
            Entry("Google Chrome"),
        ];

        IReadOnlyList<AppSearchHit> hits = AppSearch.Search(entries, "vsc");

        AppSearchHit first = Assert.Single(hits);
        Assert.Equal("Visual Studio Code", first.Entry.Name);
        Assert.Equal(100, first.Score);
        Assert.Equal([0, 7, 14], first.MatchIndexes);
        Assert.Equal("Visual Studio Code", first.MatchedText);
    }

    [Fact]
    public void Search_MatchesSubstringAndExeName()
    {
        AppEntry[] entries =
        [
            Entry("Windows Terminal"),
            Entry("Google Chrome"),
        ];

        IReadOnlyList<AppSearchHit> hits = AppSearch.Search(entries, "term");

        AppSearchHit first = Assert.Single(hits);
        Assert.Equal("Windows Terminal", first.Entry.Name);
        Assert.True(first.Score > 0);
    }

    [Fact]
    public void Search_UsesExecutableNameWhenDisplayNameDoesNotMatch()
    {
        var entry = new AppEntry
        {
            Name = "我的编辑器",
            SourcePath = @"C:\Start Menu\Editor.lnk",
            TargetPath = @"C:\Apps\Editor\code.exe",
        };

        IReadOnlyList<AppSearchHit> hits = AppSearch.Search([entry], "code");

        AppSearchHit hit = Assert.Single(hits);
        Assert.Equal("code", hit.MatchedText);
        Assert.True(hit.Score > 0);
    }

    [Fact]
    public void Search_PreservesInputOrderForTies()
    {
        AppEntry[] entries =
        [
            Entry("Foo App"),
            Entry("Foo App"),
        ];

        IReadOnlyList<AppSearchHit> hits = AppSearch.Search(entries, "foo");

        Assert.Equal(2, hits.Count);
        Assert.Same(entries[0], hits[0].Entry);
        Assert.Same(entries[1], hits[1].Entry);
        Assert.Equal(hits[0].Score, hits[1].Score);
    }

    [Fact]
    public void Search_RespectsPrecision()
    {
        AppEntry entry = Entry("Help cure hope raise on mind entity Chrome");

        Assert.Empty(AppSearch.Search([entry], "chr", SearchPrecisionScore.Regular));
        AppSearchHit hit = Assert.Single(AppSearch.Search([entry], "chr", SearchPrecisionScore.Low));
        Assert.Equal("Help cure hope raise on mind entity Chrome", hit.Entry.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Search_BlankQuery_ReturnsEmpty(string query)
    {
        AppEntry[] entries = [Entry("Chrome")];
        Assert.Empty(AppSearch.Search(entries, query));
    }

    [Fact]
    public void Search_NoMatch_ReturnsEmpty()
    {
        AppEntry[] entries = [Entry("Chrome")];
        Assert.Empty(AppSearch.Search(entries, "zzzz"));
    }
}
