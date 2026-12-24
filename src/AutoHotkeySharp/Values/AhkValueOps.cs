using System.Globalization;

namespace AHK.Values;

public enum AhkValueType
{
    Unset,
    Integer,
    Float,
    String,
    Array,
    Map,
    Object,
    Function,
}

public static class AhkValueOps
{
    public static AhkValueType TypeOf(object? value) => value switch
    {
        null => AhkValueType.Unset,
        long => AhkValueType.Integer,
        double => AhkValueType.Float,
        string => AhkValueType.String,
        AhkArray => AhkValueType.Array,
        AhkMap => AhkValueType.Map,
        AhkObject => AhkValueType.Object,
        IAhkDynamicObject => AhkValueType.Object,
        AhkFunction => AhkValueType.Function,
        _ => AhkValueType.Unset,
    };

    public static string TypeName(object? value) => TypeOf(value) switch
    {
        AhkValueType.Unset => "unset",
        AhkValueType.Integer => "Integer",
        AhkValueType.Float => "Float",
        AhkValueType.String => "String",
        AhkValueType.Array => "Array",
        AhkValueType.Map => "Map",
        AhkValueType.Object => "Object",
        AhkValueType.Function => "Func",
        _ => "Unknown",
    };

    public static bool IsTruthy(object? value) => value switch
    {
        null => false,
        long l => l != 0,
        double d => d != 0 && !double.IsNaN(d),
        string s => s.Length > 0,
        _ => true,
    };

    public static bool TryParseNumericString(string? text, out object? value)
    {
        value = null;
        if (text is null)
            return false;

        string s = text.Trim();
        if (s.Length == 0)
            return false;

        if (s.Length > 2 &&
            (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
             s.StartsWith("-0x", StringComparison.OrdinalIgnoreCase) ||
             s.StartsWith("+0x", StringComparison.OrdinalIgnoreCase)))
        {
            bool negative = s[0] == '-';
            string digits = s[(s[0] is '-' or '+' ? 3 : 2)..];
            if (long.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hex))
            {
                value = negative ? -hex : hex;
                return true;
            }
            return false;
        }

        if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
        {
            value = l;
            return true;
        }

        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) &&
            !double.IsNaN(d) && !double.IsInfinity(d))
        {
            value = d;
            return true;
        }

        return false;
    }

    public static bool IsNumeric(object? value)
    {
        if (value is long or double)
            return true;
        return value is string s && TryParseNumericString(s, out _);
    }

    public static object ToNumberValue(object? value, int line = 0, int column = 0)
    {
        switch (value)
        {
            case long:
            case double:
                return value;

            case string s:
                if (s.Trim().Length == 0)
                    return 0L;
                if (TryParseNumericString(s, out object? parsed) && parsed is not null)
                    return parsed;
                throw new AhkException($"Expected a Number but got \"{s}\".", line, column);

            case null:
                return 0L;

            default:
                throw new AhkException($"Expected a Number but got a {TypeName(value)}.", line, column);
        }
    }

    public static double AsDouble(object? number)
    {
        return number switch
        {
            long l => l,
            double d => d,
            _ => throw new InvalidOperationException("Expected a numeric value."),
        };
    }

    public static double ToDouble(object? value, int line = 0, int column = 0)
    {
        return AsDouble(ToNumberValue(value, line, column));
    }

    public static long ToInteger(object? value, int line = 0, int column = 0)
    {
        object number = ToNumberValue(value, line, column);
        if (number is long l)
            return l;

        double d = (double)number;
        if (double.IsNaN(d) || double.IsInfinity(d))
            throw new AhkException("Cannot convert a non-finite number to an integer.", line, column);
        return (long)Math.Truncate(d);
    }

    public static string ToStringValue(object? value, int line = 0, int column = 0)
    {
        switch (value)
        {
            case null:
                return string.Empty;

            case string s:
                return s;

            case long l:
                return l.ToString(CultureInfo.InvariantCulture);

            case double d:
                if (d == 0)
                    return "0";
                if (double.IsNaN(d))
                    return "nan";
                if (double.IsPositiveInfinity(d))
                    return "inf";
                if (double.IsNegativeInfinity(d))
                    return "-inf";
                return d.ToString(CultureInfo.InvariantCulture);

            default:
                throw new AhkException($"Expected a String or Number but got a {TypeName(value)}.", line, column);
        }
    }

    public static string ToDisplayString(object? value) => value switch
    {
        null => string.Empty,
        string s => s,
        long or double => ToStringValue(value),
        _ => TypeName(value),
    };

    public static bool NumericEquals(object? left, object? right)
    {
        return ToDouble(left).Equals(ToDouble(right));
    }

    public static bool ValuesEqual(object? left, object? right, bool caseSensitive)
    {
        if (ReferenceEquals(left, right))
            return true;

        left ??= string.Empty;
        right ??= string.Empty;

        if (IsNumeric(left) && IsNumeric(right))
            return ToDouble(left).Equals(ToDouble(right));

        if (left is string leftString && right is string rightString)
        {
            return string.Equals(
                leftString,
                rightString,
                caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    public static int CompareValues(object? left, object? right, int line = 0, int column = 0)
    {
        if (IsNumeric(left) && IsNumeric(right))
            return ToDouble(left).CompareTo(ToDouble(right));

        string leftString = ToStringValue(left, line, column);
        string rightString = ToStringValue(right, line, column);
        return string.Compare(leftString, rightString, StringComparison.Ordinal);
    }
}
