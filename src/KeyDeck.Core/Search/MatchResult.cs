namespace KeyDeck.Core.Search;

public sealed class MatchResult
{
    int _rawScore;

    public MatchResult(bool success, SearchPrecisionScore searchPrecision)
    {
        Success = success;
        SearchPrecision = searchPrecision;
        MatchData = [];
    }

    public MatchResult(bool success, SearchPrecisionScore searchPrecision, List<int> matchData, int rawScore)
    {
        Success = success;
        SearchPrecision = searchPrecision;
        MatchData = matchData;
        RawScore = rawScore;
    }

    public bool Success { get; set; }

    public int Score { get; private set; }

    public int RawScore
    {
        get => _rawScore;
        set
        {
            _rawScore = value;
            Score = IsSearchPrecisionScoreMet(_rawScore) ? _rawScore : 0;
        }
    }

    public List<int> MatchData { get; set; }

    public SearchPrecisionScore SearchPrecision { get; set; }

    public bool IsSearchPrecisionScoreMet() => IsSearchPrecisionScoreMet(_rawScore);

    bool IsSearchPrecisionScoreMet(int rawScore) => rawScore >= (int)SearchPrecision;
}
