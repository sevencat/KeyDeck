using System.Globalization;
using System.Text.RegularExpressions;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P1 pure functions: regular expressions, string helpers, math and time formatting.
/// </summary>
internal static class P1PureBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        RegisterStringFunctions(registry);
        RegisterMathFunctions(registry);
        RegisterTimeFunctions(registry);
    }

    static void RegisterStringFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("RegExMatch", (_, args) =>
        {
            string haystack = AhkValueOps.ToStringValue(args[0]);
            string pattern = AhkValueOps.ToStringValue(args[1]);
            long startPos = args.Length >= 4 && args[3] is not null && !(args[3] is string blank && string.IsNullOrWhiteSpace(blank))
                ? AhkValueOps.ToInteger(args[3])
                : 1;

            Regex regex = CreateRegex(pattern);
            int startIndex = ResolveStartIndex(haystack, startPos);
            try
            {
                Match match = regex.Match(haystack, startIndex);
                return match.Success ? match.Index + 1L : 0L;
            }
            catch (RegexMatchTimeoutException)
            {
                throw new AhkException("Regular expression timed out.");
            }
        }, 2, 4);

        registry.Register("RegExReplace", (_, args) =>
        {
            string haystack = AhkValueOps.ToStringValue(args[0]);
            string pattern = AhkValueOps.ToStringValue(args[1]);
            string replacement = args.Length >= 3 && args[2] is not null
                ? AhkValueOps.ToStringValue(args[2])
                : string.Empty;
            long limit = args.Length >= 5 && args[4] is not null && !(args[4] is string blank && string.IsNullOrWhiteSpace(blank))
                ? AhkValueOps.ToInteger(args[4])
                : -1;
            long startPos = args.Length >= 6 && args[5] is not null && !(args[5] is string blank2 && string.IsNullOrWhiteSpace(blank2))
                ? AhkValueOps.ToInteger(args[5])
                : 1;

            Regex regex = CreateRegex(pattern);
            int startIndex = ResolveStartIndex(haystack, startPos);
            string head = haystack[..startIndex];
            string tail = haystack[startIndex..];
            int count = limit < 0 ? int.MaxValue : (int)Math.Min(limit, int.MaxValue);
            try
            {
                return head + regex.Replace(tail, replacement, count);
            }
            catch (RegexMatchTimeoutException)
            {
                throw new AhkException("Regular expression timed out.");
            }
            catch (ArgumentException ex)
            {
                throw new AhkException($"Invalid replacement string: {ex.Message}");
            }
        }, 2, 6);

        registry.Register("StrSplit", (_, args) =>
        {
            string input = AhkValueOps.ToStringValue(args[0]);
            string delimiters = AutomationBuiltins.GetOptionalStringArg(args, 1) ?? string.Empty;
            string omitChars = AutomationBuiltins.GetOptionalStringArg(args, 2) ?? string.Empty;
            long maxParts = -1;
            if (args.Length >= 4 && args[3] is not null && !(args[3] is string blank && string.IsNullOrWhiteSpace(blank)))
                maxParts = AhkValueOps.ToInteger(args[3]);

            var result = new AhkArray();
            if (input.Length == 0)
                return result;

            if (delimiters.Length == 0)
            {
                int take = maxParts > 0 ? (int)Math.Min(maxParts, input.Length) : input.Length;
                char[] omit = omitChars.ToCharArray();
                for (int i = 0; i < take; i++)
                {
                    string item = input[i].ToString();
                    if (omit.Length > 0)
                        item = item.Trim(omit);
                    result.Push(item);
                }
                return result;
            }

            int count = maxParts > 0 ? (int)Math.Min(maxParts, int.MaxValue) : int.MaxValue;
            string[] parts = input.Split(delimiters.ToCharArray(), count, StringSplitOptions.None);
            char[] omitCharacters = omitChars.ToCharArray();
            foreach (string part in parts)
                result.Push(omitCharacters.Length > 0 ? part.Trim(omitCharacters) : part);
            return result;
        }, 1, 4);

        registry.Register("StrCompare", (_, args) =>
        {
            string left = AhkValueOps.ToStringValue(args[0]);
            string right = AhkValueOps.ToStringValue(args[1]);
            bool caseSensitive = args.Length >= 3 && AhkValueOps.IsTruthy(args[2]);
            int comparison = string.Compare(
                left,
                right,
                caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            return (long)Math.Sign(comparison);
        }, 2, 3);

        registry.Register("IsDigit", (_, args) => AllCharacters(args[0], char.IsDigit), 1, 1);
        registry.Register("IsAlpha", (_, args) => AllCharacters(args[0], char.IsLetter), 1, 1);
        registry.Register("IsAlnum", (_, args) => AllCharacters(args[0], char.IsLetterOrDigit), 1, 1);
        registry.Register("IsSpace", (_, args) => AllCharacters(args[0], char.IsWhiteSpace), 1, 1);
        registry.Register("IsUpper", (_, args) => AllCharacters(args[0], char.IsUpper), 1, 1);
        registry.Register("IsLower", (_, args) => AllCharacters(args[0], char.IsLower), 1, 1);
        registry.Register("IsXDigit", (_, args) => AllCharacters(args[0], char.IsAsciiHexDigit), 1, 1);

        registry.Register("IsInteger", (_, args) =>
        {
            object? value = args[0];
            if (value is long)
                return 1L;
            if (value is double)
                return 0L;
            if (value is string text && AhkValueOps.TryParseNumericString(text, out object? parsed))
                return parsed is long ? 1L : 0L;
            return 0L;
        }, 1, 1);

        registry.Register("IsFloat", (_, args) =>
        {
            object? value = args[0];
            if (value is double)
                return 1L;
            if (value is long)
                return 0L;
            if (value is string text && AhkValueOps.TryParseNumericString(text, out object? parsed))
                return parsed is double ? 1L : 0L;
            return 0L;
        }, 1, 1);
    }

    static void RegisterMathFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("Sin", Unary(Math.Sin), 1, 1);
        registry.Register("Cos", Unary(Math.Cos), 1, 1);
        registry.Register("Tan", Unary(Math.Tan), 1, 1);
        registry.Register("ASin", Unary(Math.Asin), 1, 1);
        registry.Register("ACos", Unary(Math.Acos), 1, 1);
        registry.Register("ATan", Unary(Math.Atan), 1, 1);
        registry.Register("ATan2", (_, args) => Math.Atan2(
            AhkValueOps.ToDouble(args[0]),
            AhkValueOps.ToDouble(args[1])), 2, 2);
        registry.Register("Ln", Unary(Math.Log), 1, 1);
        registry.Register("Log", Unary(Math.Log10), 1, 1);
        registry.Register("Exp", Unary(Math.Exp), 1, 1);
        registry.Register("Pow", (_, args) => Math.Pow(
            AhkValueOps.ToDouble(args[0]),
            AhkValueOps.ToDouble(args[1])), 2, 2);
        registry.Register("IsNaN", (_, args) =>
        {
            object? value = args[0];
            if (value is double floating)
                return double.IsNaN(floating) ? 1L : 0L;
            if (value is string text)
            {
                string trimmed = text.Trim();
                return trimmed.Equals("nan", StringComparison.OrdinalIgnoreCase) ? 1L : 0L;
            }
            return 0L;
        }, 1, 1);
    }

    static void RegisterTimeFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("FormatTime", (context, args) =>
        {
            string timestamp = AutomationBuiltins.GetOptionalStringArg(args, 0) ?? string.Empty;
            string? format = AutomationBuiltins.GetOptionalStringArg(args, 1);
            DateTime value = AhkTime.Parse(timestamp, context.LineNumber, context.ColumnNumber);
            return AhkTime.Format(value, format);
        }, 0, 2);

        registry.Register("DateAdd", (context, args) =>
        {
            DateTime value = AhkTime.Parse(AhkValueOps.ToStringValue(args[0]), context.LineNumber, context.ColumnNumber);
            string units = AhkValueOps.ToStringValue(args[1]);
            long amount = AhkValueOps.ToInteger(args[2]);
            return AhkTime.FormatStamp(AhkTime.AddUnits(value, units, amount));
        }, 3, 3);

        registry.Register("DateDiff", (context, args) =>
        {
            DateTime left = AhkTime.Parse(AhkValueOps.ToStringValue(args[0]), context.LineNumber, context.ColumnNumber);
            DateTime right = AhkTime.Parse(AhkValueOps.ToStringValue(args[1]), context.LineNumber, context.ColumnNumber);
            string units = AhkValueOps.ToStringValue(args[2]);
            return AhkTime.DiffUnits(left, right, units);
        }, 3, 3);
    }

    static AhkBuiltinFunction Unary(Func<double, double> operation) =>
        (_, args) => operation(AhkValueOps.ToDouble(args[0]));

    static long AllCharacters(object? value, Func<char, bool> predicate)
    {
        string text = AhkValueOps.ToStringValue(value);
        if (text.Length == 0)
            return 0;
        foreach (char ch in text)
        {
            if (!predicate(ch))
                return 0;
        }
        return 1;
    }

    static int ResolveStartIndex(string text, long startPos)
    {
        if (startPos > 0)
            return (int)Math.Min(startPos - 1, text.Length);
        if (startPos < 0)
            return Math.Max(0, text.Length + (int)startPos);
        return 0;
    }

    static Regex CreateRegex(string pattern)
    {
        (RegexOptions options, string body) = ParseRegexPattern(pattern);
        try
        {
            return new Regex(body, options, TimeSpan.FromSeconds(2));
        }
        catch (ArgumentException ex)
        {
            throw new AhkException($"Invalid regular expression \"{pattern}\": {ex.Message}");
        }
    }

    static (RegexOptions Options, string Pattern) ParseRegexPattern(string pattern)
    {
        RegexOptions options = RegexOptions.None;
        string remaining = pattern;
        while (remaining.Length > 2)
        {
            int close = remaining.IndexOf(')');
            if (close <= 0)
                break;
            string prefix = remaining[..close];
            bool allFlags = true;
            foreach (char flag in prefix)
            {
                if ("imsx".IndexOf(flag) < 0)
                {
                    allFlags = false;
                    break;
                }
            }
            if (!allFlags)
                break;

            foreach (char flag in prefix)
            {
                options |= flag switch
                {
                    'i' => RegexOptions.IgnoreCase,
                    'm' => RegexOptions.Multiline,
                    's' => RegexOptions.Singleline,
                    'x' => RegexOptions.IgnorePatternWhitespace,
                    _ => RegexOptions.None,
                };
            }
            remaining = remaining[(close + 1)..];
        }
        return (options, remaining);
    }
}
