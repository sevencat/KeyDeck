using System.Globalization;
using System.Text;

namespace AHK.Runtime;

/// <summary>
/// Timestamp parsing/formatting helpers shared by file time functions and pure time functions.
/// Input timestamps follow the AHK <c>YYYYMMDDHH24MISS</c> convention (trailing parts optional).
/// </summary>
internal static class AhkTime
{
    public const string StampFormat = "yyyyMMddHHmmss";
    public const string DefaultDisplayFormat = "MMMM d, yyyy h:mm tt";

    public static DateTime Parse(string? text, int line = 0, int column = 0)
    {
        if (string.IsNullOrWhiteSpace(text))
            return DateTime.Now;

        string trimmed = text.Trim();
        if (trimmed.Length is 4 or 6 or 8 or 10 or 12 or 14 && IsAllDigits(trimmed))
        {
            int year = ParsePart(trimmed, 0, 4);
            int month = trimmed.Length >= 6 ? ParsePart(trimmed, 4, 2) : 1;
            int day = trimmed.Length >= 8 ? ParsePart(trimmed, 6, 2) : 1;
            int hour = trimmed.Length >= 10 ? ParsePart(trimmed, 8, 2) : 0;
            int minute = trimmed.Length >= 12 ? ParsePart(trimmed, 10, 2) : 0;
            int second = trimmed.Length >= 14 ? ParsePart(trimmed, 12, 2) : 0;
            try
            {
                return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Local);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                throw new AhkException($"Invalid timestamp \"{text}\": {ex.Message}", line, column, ex);
            }
        }

        if (DateTime.TryParse(trimmed, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime current) ||
            DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out current))
        {
            return DateTime.SpecifyKind(current, DateTimeKind.Local);
        }

        throw new AhkException($"Invalid timestamp \"{text}\".", line, column);
    }

    public static string FormatStamp(DateTime value) => value.ToString(StampFormat, CultureInfo.InvariantCulture);

    /// <summary>Formats with AHK-style format tokens (a .NET-compatible superset; <c>YYYY</c>/<c>YY</c> are accepted).</summary>
    public static string Format(DateTime value, string? format)
    {
        string pattern = string.IsNullOrEmpty(format) ? DefaultDisplayFormat : format;
        return value.ToString(NormalizeFormat(pattern), CultureInfo.InvariantCulture);
    }

    static string NormalizeFormat(string format)
    {
        if (format.IndexOf('Y') < 0)
            return format;

        var builder = new StringBuilder(format.Length);
        int index = 0;
        while (index < format.Length)
        {
            if (index + 4 <= format.Length && string.CompareOrdinal(format, index, "YYYY", 0, 4) == 0)
            {
                builder.Append("yyyy");
                index += 4;
            }
            else if (index + 2 <= format.Length && string.CompareOrdinal(format, index, "YY", 0, 2) == 0)
            {
                builder.Append("yy");
                index += 2;
            }
            else
            {
                builder.Append(format[index]);
                index++;
            }
        }
        return builder.ToString();
    }

    public static DateTime AddUnits(DateTime value, string units, long amount)
    {
        string normalized = NormalizeUnits(units);
        return normalized switch
        {
            "milliseconds" => value.AddMilliseconds(amount),
            "seconds" => value.AddSeconds(amount),
            "minutes" => value.AddMinutes(amount),
            "hours" => value.AddHours(amount),
            "days" => value.AddDays(amount),
            "weeks" => value.AddDays(amount * 7d),
            "months" => value.AddMonths((int)amount),
            "years" => value.AddYears((int)amount),
            _ => throw new AhkException($"Invalid time unit \"{units}\"."),
        };
    }

    public static long DiffUnits(DateTime left, DateTime right, string units)
    {
        string normalized = NormalizeUnits(units);
        TimeSpan difference = left - right;
        return normalized switch
        {
            "milliseconds" => (long)difference.TotalMilliseconds,
            "seconds" => (long)difference.TotalSeconds,
            "minutes" => (long)difference.TotalMinutes,
            "hours" => (long)difference.TotalHours,
            "days" => (long)difference.TotalDays,
            "weeks" => (long)(difference.TotalDays / 7d),
            "months" => CalendarDiff(left, right, months: true),
            "years" => CalendarDiff(left, right, months: false),
            _ => throw new AhkException($"Invalid time unit \"{units}\"."),
        };
    }

    static long CalendarDiff(DateTime left, DateTime right, bool months)
    {
        int sign = left >= right ? 1 : -1;
        DateTime start = left >= right ? right : left;
        DateTime end = left >= right ? left : right;

        if (months)
        {
            int count = (end.Year - start.Year) * 12 + (end.Month - start.Month);
            if (start.AddMonths(count) > end)
                count--;
            return sign * (long)count;
        }

        int years = end.Year - start.Year;
        if (start.AddYears(years) > end)
            years--;
        return sign * (long)years;
    }

    static string NormalizeUnits(string units)
    {
        string key = (units ?? string.Empty).Trim().ToLowerInvariant();
        return key switch
        {
            "ms" or "millisecond" or "milliseconds" => "milliseconds",
            "s" or "sec" or "second" or "seconds" => "seconds",
            "min" or "minute" or "minutes" => "minutes",
            "h" or "hr" or "hour" or "hours" => "hours",
            "d" or "day" or "days" => "days",
            "w" or "week" or "weeks" => "weeks",
            "mo" or "month" or "months" => "months",
            "y" or "year" or "years" => "years",
            _ => key,
        };
    }

    static bool IsAllDigits(string text)
    {
        foreach (char ch in text)
        {
            if (ch is < '0' or > '9')
                return false;
        }
        return true;
    }

    static int ParsePart(string text, int start, int length)
    {
        return int.Parse(text.AsSpan(start, length), NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
