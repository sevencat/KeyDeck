namespace KeyDeck.Core.Search;

public sealed class StringMatcher
{
    static readonly MatchOption s_defaultOption = new();

    public SearchPrecisionScore SearchPrecision { get; set; } = SearchPrecisionScore.Regular;

    public MatchResult FuzzyMatch(string query, string stringToCompare) =>
        FuzzyMatch(query, stringToCompare, s_defaultOption);

    /// <summary>
    /// Acronym + fuzzy substring matcher ported from Flow Launcher's StringMatcher.
    /// </summary>
    public MatchResult FuzzyMatch(string query, string stringToCompare, MatchOption option)
    {
        if (string.IsNullOrEmpty(stringToCompare) || string.IsNullOrWhiteSpace(query))
            return new MatchResult(false, SearchPrecision);

        query = query.Trim();

        int currentAcronymQueryIndex = 0;
        var acronymMatchData = new List<int>();
        int acronymsTotalCount = 0;
        int acronymsMatched = 0;

        string fullStringToCompareWithoutCase = option.IgnoreCase ? stringToCompare.ToLowerInvariant() : stringToCompare;
        string queryWithoutCase = option.IgnoreCase ? query.ToLowerInvariant() : query;

        string[] querySubstrings = queryWithoutCase.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (querySubstrings.Length == 0)
            return new MatchResult(false, SearchPrecision);

        int currentQuerySubstringIndex = 0;
        string currentQuerySubstring = querySubstrings[currentQuerySubstringIndex];
        int currentQuerySubstringCharacterIndex = 0;

        int firstMatchIndex = -1;
        int firstMatchIndexInWord = -1;
        int lastMatchIndex = 0;
        bool allQuerySubstringsMatched = false;
        bool matchFoundInPreviousLoop = false;
        bool allSubstringsContainedInCompareString = true;

        var indexList = new List<int>();
        var spaceIndices = new List<int>();

        for (int compareStringIndex = 0; compareStringIndex < fullStringToCompareWithoutCase.Length; compareStringIndex++)
        {
            if (currentAcronymQueryIndex >= query.Length && acronymsMatched == query.Length)
            {
                if (IsAcronymCount(stringToCompare, compareStringIndex))
                    acronymsTotalCount++;
                continue;
            }

            if (currentAcronymQueryIndex >= query.Length)
                break;

            if (fullStringToCompareWithoutCase[compareStringIndex] == ' ' && currentQuerySubstringIndex == 0)
                spaceIndices.Add(compareStringIndex);

            if (IsAcronym(stringToCompare, compareStringIndex) &&
                fullStringToCompareWithoutCase[compareStringIndex] == queryWithoutCase[currentAcronymQueryIndex])
            {
                acronymMatchData.Add(compareStringIndex);
                acronymsMatched++;
                currentAcronymQueryIndex++;
            }

            if (IsAcronymCount(stringToCompare, compareStringIndex))
                acronymsTotalCount++;

            if (allQuerySubstringsMatched ||
                fullStringToCompareWithoutCase[compareStringIndex] != currentQuerySubstring[currentQuerySubstringCharacterIndex])
            {
                matchFoundInPreviousLoop = false;
                continue;
            }

            if (firstMatchIndex < 0)
                firstMatchIndex = compareStringIndex;

            if (currentQuerySubstringCharacterIndex == 0)
            {
                matchFoundInPreviousLoop = true;
                firstMatchIndexInWord = compareStringIndex;
            }
            else if (!matchFoundInPreviousLoop)
            {
                int startIndexToVerify = compareStringIndex - currentQuerySubstringCharacterIndex;

                if (AllPreviousCharsMatched(startIndexToVerify, currentQuerySubstringCharacterIndex,
                    fullStringToCompareWithoutCase, currentQuerySubstring))
                {
                    matchFoundInPreviousLoop = true;
                    firstMatchIndex = currentQuerySubstringIndex == 0 ? startIndexToVerify : firstMatchIndex;
                    indexList = GetUpdatedIndexList(startIndexToVerify, currentQuerySubstringCharacterIndex,
                        firstMatchIndexInWord, indexList);
                }
            }

            lastMatchIndex = compareStringIndex + 1;
            indexList.Add(compareStringIndex);
            currentQuerySubstringCharacterIndex++;

            if (currentQuerySubstringCharacterIndex == currentQuerySubstring.Length)
            {
                allSubstringsContainedInCompareString =
                    matchFoundInPreviousLoop && allSubstringsContainedInCompareString;

                currentQuerySubstringIndex++;
                allQuerySubstringsMatched =
                    AllQuerySubstringsMatched(currentQuerySubstringIndex, querySubstrings.Length);

                if (allQuerySubstringsMatched)
                    continue;

                currentQuerySubstring = querySubstrings[currentQuerySubstringIndex];
                currentQuerySubstringCharacterIndex = 0;
            }
        }

        if (acronymsMatched > 0 && acronymsMatched == query.Length)
        {
            int matchedGroups = CountDistinctAcronymGroups(acronymMatchData, stringToCompare);
            if (acronymsTotalCount > 0)
            {
                int acronymScore = matchedGroups * 100 / acronymsTotalCount;
                if (acronymScore >= (int)SearchPrecision)
                {
                    acronymMatchData = acronymMatchData.Distinct().ToList();
                    return new MatchResult(true, SearchPrecision, acronymMatchData, acronymScore);
                }
            }
        }

        if (allQuerySubstringsMatched && firstMatchIndex >= 0)
        {
            int nearestSpaceIndex = CalculateClosestSpaceIndex(spaceIndices, firstMatchIndex);
            int score = CalculateSearchScore(query, stringToCompare, firstMatchIndex - nearestSpaceIndex - 1,
                spaceIndices, lastMatchIndex - firstMatchIndex, allSubstringsContainedInCompareString);
            var resultList = indexList.Distinct().ToList();
            return new MatchResult(true, SearchPrecision, resultList, score);
        }

        return new MatchResult(false, SearchPrecision);
    }

    static bool IsAcronym(string stringToCompare, int compareStringIndex) =>
        IsAcronymChar(stringToCompare, compareStringIndex) || IsAcronymNumber(stringToCompare, compareStringIndex);

    static bool IsAcronymCount(string stringToCompare, int compareStringIndex)
    {
        if (IsAcronymChar(stringToCompare, compareStringIndex))
            return true;

        if (IsAcronymNumber(stringToCompare, compareStringIndex))
            return compareStringIndex == 0 || !IsAcronymNumber(stringToCompare, compareStringIndex - 1);

        return false;
    }

    static bool IsAcronymChar(string stringToCompare, int compareStringIndex) =>
        char.IsUpper(stringToCompare[compareStringIndex]) ||
        compareStringIndex == 0 ||
        char.IsWhiteSpace(stringToCompare[compareStringIndex - 1]);

    static bool IsAcronymNumber(string stringToCompare, int compareStringIndex) =>
        char.IsAsciiDigit(stringToCompare[compareStringIndex]);

    static int CountDistinctAcronymGroups(List<int> matchedIndices, string stringToCompare)
    {
        int groups = 0;
        var processedIndices = new HashSet<int>();

        foreach (int matchedIndex in matchedIndices)
        {
            if (!processedIndices.Add(matchedIndex))
                continue;

            groups += 1;

            if (!IsAcronymNumber(stringToCompare, matchedIndex))
                continue;

            int digitRunEnd = matchedIndex;
            while (digitRunEnd < stringToCompare.Length - 1 && IsAcronymNumber(stringToCompare, digitRunEnd + 1))
            {
                digitRunEnd += 1;
                processedIndices.Add(digitRunEnd);
            }
        }

        return groups;
    }

    static int CalculateClosestSpaceIndex(List<int> spaceIndices, int firstMatchIndex)
    {
        int closestSpaceIndex = -1;
        foreach (int index in spaceIndices)
        {
            if (index < firstMatchIndex)
                closestSpaceIndex = index;
            else
                break;
        }
        return closestSpaceIndex;
    }

    static bool AllPreviousCharsMatched(int startIndexToVerify, int currentQuerySubstringCharacterIndex,
        string fullStringToCompareWithoutCase, string currentQuerySubstring)
    {
        bool allMatch = true;
        for (int indexToCheck = 0; indexToCheck < currentQuerySubstringCharacterIndex; indexToCheck++)
        {
            if (fullStringToCompareWithoutCase[startIndexToVerify + indexToCheck] !=
                currentQuerySubstring[indexToCheck])
            {
                allMatch = false;
            }
        }
        return allMatch;
    }

    static List<int> GetUpdatedIndexList(int startIndexToVerify, int currentQuerySubstringCharacterIndex,
        int firstMatchIndexInWord, List<int> indexList)
    {
        var updatedList = new List<int>();
        indexList.RemoveAll(x => x >= firstMatchIndexInWord);
        updatedList.AddRange(indexList);
        for (int indexToCheck = 0; indexToCheck < currentQuerySubstringCharacterIndex; indexToCheck++)
        {
            updatedList.Add(startIndexToVerify + indexToCheck);
        }
        return updatedList;
    }

    static bool AllQuerySubstringsMatched(int currentQuerySubstringIndex, int querySubstringsLength) =>
        currentQuerySubstringIndex >= querySubstringsLength;

    static int CalculateSearchScore(string query, string stringToCompare, int firstIndex, List<int> spaceIndices,
        int matchLen, bool allSubstringsContainedInCompareString)
    {
        int score = 100 * (query.Length + 1) / ((1 + firstIndex) + (matchLen + 1));

        if (firstIndex == 0 && allSubstringsContainedInCompareString)
            score -= spaceIndices.Count;

        if (stringToCompare.Length - query.Length < 5)
            score += 20;
        else if (stringToCompare.Length - query.Length < 10)
            score += 10;

        if (allSubstringsContainedInCompareString)
        {
            int count = query.Count(c => !char.IsWhiteSpace(c));
            const int threshold = 4;
            if (count <= threshold)
                score += count * 10;
            else
                score += threshold * 10 + (count - threshold) * 5;
        }

        return score;
    }
}

public sealed class MatchOption
{
    public bool IgnoreCase { get; set; } = true;
}
