using KeyDeck.Core.Search;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class StringMatcherTests
{
    const string Chrome = "Chrome";
    const string CandyCrushSagaFromKing = "Candy Crush Saga from King";
    const string HelpCureHopeRaiseOnMindEntityChrome = "Help cure hope raise on mind entity Chrome";
    const string UninstallOrChangeProgramsOnYourComputer = "Uninstall or change programs on your computer";
    const string LastIsChrome = "Last is chrome";
    const string MicrosoftSqlServerManagementStudio = "Microsoft SQL Server Management Studio";
    const string VisualStudioCode = "Visual Studio Code";

    [Fact]
    public void MatchTest_OrdersResultsByScore()
    {
        var sources = new List<string>
        {
            "file open in browser-test",
            "Install Package",
            "add new bsd",
            "Inste",
            "aac",
        };

        var matcher = new StringMatcher();
        var results = sources
            .Select(str => (Title: str, Score: matcher.FuzzyMatch("inst", str).RawScore))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ToList();

        Assert.Equal(3, results.Count);
        Assert.Equal("Inste", results[0].Title);
        Assert.Equal("Install Package", results[1].Title);
        Assert.Equal("file open in browser-test", results[2].Title);
    }

    [Fact]
    public void NotAllCharactersFound_ReturnsZeroScore()
    {
        var matcher = new StringMatcher();
        Assert.Equal(0, matcher.FuzzyMatch("Chrome", "Can have rum only in my glass").RawScore);
    }

    [Theory]
    [InlineData(Chrome, Chrome, 157)]
    [InlineData(Chrome, LastIsChrome, 145)]
    [InlineData("chro", HelpCureHopeRaiseOnMindEntityChrome, 50)]
    [InlineData("chr", HelpCureHopeRaiseOnMindEntityChrome, 30)]
    [InlineData(Chrome, UninstallOrChangeProgramsOnYourComputer, 21)]
    [InlineData(Chrome, CandyCrushSagaFromKing, 0)]
    [InlineData("sql", MicrosoftSqlServerManagementStudio, 109)]
    [InlineData("sql  manag", MicrosoftSqlServerManagementStudio, 120)]
    public void FuzzyScoring_MatchesFlowLauncherScores(string query, string compare, int expectedScore)
    {
        var matcher = new StringMatcher { SearchPrecision = SearchPrecisionScore.Regular };
        Assert.Equal(expectedScore, matcher.FuzzyMatch(query, compare).RawScore);
    }

    [Theory]
    [InlineData("goo", "Google Chrome", SearchPrecisionScore.Regular, true)]
    [InlineData("chr", "Google Chrome", SearchPrecisionScore.Low, true)]
    [InlineData("chr", "Chrome", SearchPrecisionScore.Regular, true)]
    [InlineData("chr", HelpCureHopeRaiseOnMindEntityChrome, SearchPrecisionScore.Regular, false)]
    [InlineData("chr", HelpCureHopeRaiseOnMindEntityChrome, SearchPrecisionScore.Low, true)]
    [InlineData("chr", CandyCrushSagaFromKing, SearchPrecisionScore.Regular, false)]
    [InlineData("chr", CandyCrushSagaFromKing, SearchPrecisionScore.None, true)]
    [InlineData("ccs", CandyCrushSagaFromKing, SearchPrecisionScore.Low, true)]
    [InlineData("cand", CandyCrushSagaFromKing, SearchPrecisionScore.Regular, true)]
    [InlineData("cand", HelpCureHopeRaiseOnMindEntityChrome, SearchPrecisionScore.Regular, false)]
    [InlineData("vsc", VisualStudioCode, SearchPrecisionScore.Regular, true)]
    [InlineData("vs", VisualStudioCode, SearchPrecisionScore.Regular, true)]
    [InlineData("vc", VisualStudioCode, SearchPrecisionScore.Regular, true)]
    [InlineData("vts", VisualStudioCode, SearchPrecisionScore.Regular, false)]
    [InlineData("vcs", VisualStudioCode, SearchPrecisionScore.Regular, false)]
    [InlineData("wt", "Windows Terminal From Microsoft Store", SearchPrecisionScore.Regular, false)]
    [InlineData("vsp", "Visual Studio 2019 Preview", SearchPrecisionScore.Regular, true)]
    [InlineData("vsp", "2019 Visual Studio Preview", SearchPrecisionScore.Regular, true)]
    [InlineData("2019p", "Visual Studio 2019 Preview", SearchPrecisionScore.Regular, true)]
    public void PrecisionFiltering_MatchesFlowLauncherBehavior(
        string query, string compare, SearchPrecisionScore precision, bool expected)
    {
        var matcher = new StringMatcher { SearchPrecision = precision };
        Assert.Equal(expected, matcher.FuzzyMatch(query, compare).IsSearchPrecisionScoreMet());
    }

    [Theory]
    [InlineData("exce", "OverLeaf-Latex: An online LaTeX editor", SearchPrecisionScore.Regular, false)]
    [InlineData("term", "Windows Terminal (Preview)", SearchPrecisionScore.Regular, true)]
    [InlineData("sql s managa", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, false)]
    [InlineData("sql s manag", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("sql manag", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("sql", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("sql serv", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("sql studio", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("mic", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("mssms", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("msms", MicrosoftSqlServerManagementStudio, SearchPrecisionScore.Regular, true)]
    [InlineData("chr", "Shutdown", SearchPrecisionScore.Regular, false)]
    [InlineData("ch r", "Change settings for text-to-speech and for speech recognition (if installed).", SearchPrecisionScore.Regular, true)]
    [InlineData("a test", "This is a test", SearchPrecisionScore.Regular, true)]
    [InlineData("test", "This is a test", SearchPrecisionScore.Regular, true)]
    [InlineData("cod", VisualStudioCode, SearchPrecisionScore.Regular, true)]
    [InlineData("code", VisualStudioCode, SearchPrecisionScore.Regular, true)]
    [InlineData("codes", "Visual Studio Codes", SearchPrecisionScore.Regular, true)]
    public void MultiSubstringMatching_MatchesFlowLauncherBehavior(
        string query, string compare, SearchPrecisionScore precision, bool expected)
    {
        var matcher = new StringMatcher { SearchPrecision = precision };
        Assert.Equal(expected, matcher.FuzzyMatch(query, compare).IsSearchPrecisionScoreMet());
    }

    [Theory]
    [InlineData("vsc", "Visual Studio Code", 100)]
    [InlineData("jbr", "JetBrain Rider", 100)]
    [InlineData("jr", "JetBrain Rider", 66)]
    [InlineData("vs", "Visual Studio", 100)]
    [InlineData("vs", "Visual Studio Preview", 66)]
    [InlineData("vsp", "Visual Studio Preview", 100)]
    [InlineData("pc", "postman canary", 100)]
    [InlineData("psc", "Postman super canary", 100)]
    [InlineData("psc", "Postman super Canary", 100)]
    [InlineData("vsp", "Visual Studio", 0)]
    [InlineData("vps", "Visual Studio", 0)]
    [InlineData(Chrome, HelpCureHopeRaiseOnMindEntityChrome, 75)]
    [InlineData("vs2", "Visual Studio 2019", 100)]
    [InlineData("vs19", "Visual Studio 2019", 100)]
    [InlineData("vs2019", "Visual Studio 2019", 100)]
    [InlineData("v29", "Visual Studio 2019", 66)]
    [InlineData("v2019", "Visual Studio 2019", 66)]
    [InlineData("v19", "Visual Studio 2019", 66)]
    [InlineData("vs19", "Visual Studio 2018", 0)]
    [InlineData("vs19", "Visual Studio 19", 100)]
    [InlineData("vs2019", "VisualStudio2019", 100)]
    [InlineData("vs2019", "visualStudio2019", 100)]
    public void AcronymMatching_ReturnsExpectedScore(string query, string compare, int expectedScore)
    {
        var matcher = new StringMatcher();
        Assert.Equal(expectedScore, matcher.FuzzyMatch(query, compare).Score);
    }

    [Theory]
    [InlineData("man", "Task Manager", "eManual")]
    [InlineData("term", "Windows Terminal", "Character Map")]
    [InlineData("winterm", "Windows Terminal", "Cygwin64 Terminal")]
    public void Scoring_PrefersMatchAtStartOfWord(string query, string first, string second)
    {
        var matcher = new StringMatcher { SearchPrecision = SearchPrecisionScore.Regular };
        Assert.True(matcher.FuzzyMatch(query, first).Score > matcher.FuzzyMatch(query, second).Score);
    }

    [Theory]
    [InlineData("red", "red colour", "metro red")]
    [InlineData("red", "this red colour", "this colour red")]
    [InlineData("red", "this red colour", "this colour is very red")]
    [InlineData("red", "this red colour", "this colour is surprisingly super awesome red and cool")]
    [InlineData("red", "this colour is surprisingly super red very and cool", "this colour is surprisingly super very red and cool")]
    public void Scoring_PrefersMatchCloserToIndexZero(string query, string first, string second)
    {
        var matcher = new StringMatcher { SearchPrecision = SearchPrecisionScore.Regular };
        Assert.True(matcher.FuzzyMatch(query, first).Score > matcher.FuzzyMatch(query, second).Score);
    }

    [Fact]
    public void Acronym_MatchDataContainsMatchedIndices()
    {
        var matcher = new StringMatcher();
        MatchResult result = matcher.FuzzyMatch("vsc", "Visual Studio Code");
        Assert.Equal([0, 7, 14], result.MatchData);
        Assert.True(result.Success);
    }

    [Theory]
    [InlineData("", "Chrome")]
    [InlineData("   ", "Chrome")]
    [InlineData("chr", "")]
    public void EmptyQueryOrCompare_ReturnsNoMatch(string query, string compare)
    {
        var matcher = new StringMatcher();
        MatchResult result = matcher.FuzzyMatch(query, compare);
        Assert.False(result.Success);
        Assert.Equal(0, result.RawScore);
        Assert.Equal(0, result.Score);
    }
}
