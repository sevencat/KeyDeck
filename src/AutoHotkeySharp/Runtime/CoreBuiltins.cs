using System.Globalization;
using System.Text;
using AHK.Values;

namespace AHK.Runtime;

internal static class CoreBuiltins
{
    public static BuiltinFunctionRegistry CreateRegistry()
    {
        var registry = new BuiltinFunctionRegistry();
        RegisterCoreFunctions(registry);
        P1PureBuiltins.Register(registry);
        BufferBuiltins.Register(registry);
        AutomationBuiltins.Register(registry);
        ScriptGuiBuiltins.Register(registry);
        return registry;
    }

    static void RegisterCoreFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("StrLen", (_, args) => (long)AhkValueOps.ToStringValue(args[0]).Length, 1, 1);
        registry.Register("SubStr", (_, args) => SubStr(args), 2, 3);
        registry.Register("StrUpper", (_, args) => AhkValueOps.ToStringValue(args[0]).ToUpperInvariant(), 1, 1);
        registry.Register("StrLower", (_, args) => AhkValueOps.ToStringValue(args[0]).ToLowerInvariant(), 1, 1);
        registry.Register("Trim", (_, args) => Trim(args, TrimKind.Both), 1, 2);
        registry.Register("LTrim", (_, args) => Trim(args, TrimKind.Start), 1, 2);
        registry.Register("RTrim", (_, args) => Trim(args, TrimKind.End), 1, 2);
        registry.Register("InStr", (_, args) => InStr(args), 2, 4);
        registry.Register("StrReplace", (_, args) => StrReplace(args), 2, 5);
        registry.Register("UriEncode", (_, args) => UriEncode(AhkValueOps.ToStringValue(args[0])), 1, 1);

        registry.Register("Integer", (_, args) => AhkValueOps.ToInteger(args[0]), 1, 1);
        registry.Register("Float", (_, args) => AhkValueOps.ToDouble(args[0]), 1, 1);
        registry.Register("Number", (_, args) => AhkValueOps.ToNumberValue(args[0]), 1, 1);
        registry.Register("String", (_, args) => AhkValueOps.ToStringValue(args[0]), 1, 1);
        registry.Register("IsNumber", (_, args) => AhkValueOps.IsNumeric(args[0]) ? 1L : 0L, 1, 1);
        registry.Register("IsObject", (_, args) => args[0] is AhkArray or AhkMap or AhkObject or AhkFunction or IAhkDynamicObject ? 1L : 0L, 1, 1);
        registry.Register("Type", (_, args) => AhkValueOps.TypeName(args[0]), 1, 1);

        registry.Register("Abs", (_, args) => Abs(args[0]), 1, 1);
        registry.Register("Round", (_, args) => Round(args), 1, 2);
        registry.Register("Floor", (_, args) => (long)Math.Floor(AhkValueOps.ToDouble(args[0])), 1, 1);
        registry.Register("Ceil", (_, args) => (long)Math.Ceiling(AhkValueOps.ToDouble(args[0])), 1, 1);
        registry.Register("Sqrt", (_, args) => Math.Sqrt(AhkValueOps.ToDouble(args[0])), 1, 1);
        registry.Register("Min", (_, args) => MinMax(args, isMax: false), 1, int.MaxValue);
        registry.Register("Max", (_, args) => MinMax(args, isMax: true), 1, int.MaxValue);
        registry.Register("Mod", (_, args) => Mod(args), 2, 2);
        registry.Register("Chr", (_, args) => Chr(args[0]), 1, 1);
        registry.Register("Ord", (_, args) => Ord(args[0]), 1, 1);
        registry.Register("Format", (_, args) => Format(args), 1, int.MaxValue);

        registry.Register("Func", (context, args) =>
        {
            string name = AhkValueOps.ToStringValue(args[0]);
            return context.Interpreter.ResolveFunction(name);
        }, 1, 1);

        registry.Register("Array", (_, args) =>
        {
            var array = new AhkArray();
            foreach (object? argument in args)
                array.Push(argument);
            return array;
        }, 0, int.MaxValue);

        registry.Register("Map", (_, args) =>
        {
            if (args.Length % 2 != 0)
                throw new AhkException("Map requires an even number of arguments (key, value pairs).");
            var map = new AhkMap();
            for (int i = 0; i < args.Length; i += 2)
                map.Set(args[i], args[i + 1]);
            return map;
        }, 0, int.MaxValue);

        registry.Register("Object", (_, args) =>
        {
            if (args.Length % 2 != 0)
                throw new AhkException("Object requires an even number of arguments (name, value pairs).");
            var obj = new AhkObject();
            for (int i = 0; i < args.Length; i += 2)
                obj.SetProperty(AhkValueOps.ToStringValue(args[i]), args[i + 1]);
            return obj;
        }, 0, int.MaxValue);
    }

    static string SubStr(object?[] args)
    {
        string text = AhkValueOps.ToStringValue(args[0]);
        long start = AhkValueOps.ToInteger(args[1]);

        int startIndex;
        if (start > 0)
            startIndex = (int)Math.Min(start - 1, text.Length);
        else if (start < 0)
            startIndex = Math.Max(0, text.Length + (int)start);
        else
            startIndex = 0;

        if (startIndex >= text.Length)
            return string.Empty;

        if (args.Length < 3)
            return text[startIndex..];

        long length = AhkValueOps.ToInteger(args[2]);
        int available = text.Length - startIndex;
        int take = length < 0
            ? Math.Max(0, available + (int)length)
            : (int)Math.Min(length, available);
        return take <= 0 ? string.Empty : text.Substring(startIndex, take);
    }

    enum TrimKind
    {
        Start,
        End,
        Both,
    }

    static string Trim(object?[] args, TrimKind kind)
    {
        string text = AhkValueOps.ToStringValue(args[0]);
        char[] characters = args.Length >= 2
            ? AhkValueOps.ToStringValue(args[1]).ToCharArray()
            : [' ', '\t', '\r', '\n'];

        return kind switch
        {
            TrimKind.Start => text.TrimStart(characters),
            TrimKind.End => text.TrimEnd(characters),
            _ => text.Trim(characters),
        };
    }

    static string UriEncode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        var builder = new StringBuilder(bytes.Length * 3);
        foreach (byte b in bytes)
        {
            if ((b >= 0x30 && b <= 0x39)
                || (b >= 0x41 && b <= 0x5A)
                || (b >= 0x61 && b <= 0x7A)
                || b == 0x2D || b == 0x2E || b == 0x5F || b == 0x7E)
            {
                builder.Append((char)b);
            }
            else
            {
                builder.Append('%');
                builder.Append(((int)b).ToString("X2", CultureInfo.InvariantCulture));
            }
        }
        return builder.ToString();
    }

    static long InStr(object?[] args)
    {
        string haystack = AhkValueOps.ToStringValue(args[0]);
        string needle = AhkValueOps.ToStringValue(args[1]);
        bool caseSensitive = args.Length >= 3 && AhkValueOps.IsTruthy(args[2]);
        long start = args.Length >= 4 ? AhkValueOps.ToInteger(args[3]) : 1;

        int startIndex;
        if (start > 0)
            startIndex = (int)Math.Min(start - 1, haystack.Length);
        else if (start < 0)
            startIndex = Math.Max(0, haystack.Length + (int)start);
        else
            startIndex = 0;

        if (startIndex > haystack.Length)
            return 0;

        int index = haystack.IndexOf(
            needle,
            startIndex,
            caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        return index < 0 ? 0 : index + 1L;
    }

    static string StrReplace(object?[] args)
    {
        string haystack = AhkValueOps.ToStringValue(args[0]);
        string needle = AhkValueOps.ToStringValue(args[1]);
        string replacement = args.Length >= 3 ? AhkValueOps.ToStringValue(args[2]) : string.Empty;
        bool caseSensitive = args.Length >= 4 && AhkValueOps.IsTruthy(args[3]);
        long limit = args.Length >= 5 ? AhkValueOps.ToInteger(args[4]) : -1;

        if (needle.Length == 0)
            return haystack;

        StringComparison comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var builder = new StringBuilder(haystack.Length);
        int position = 0;
        long replaced = 0;

        while (position <= haystack.Length)
        {
            if (limit >= 0 && replaced >= limit)
                break;

            int index = haystack.IndexOf(needle, position, comparison);
            if (index < 0)
                break;

            builder.Append(haystack, position, index - position);
            builder.Append(replacement);
            position = index + needle.Length;
            replaced++;
        }

        builder.Append(haystack, position, haystack.Length - position);
        return builder.ToString();
    }

    static object Abs(object? value)
    {
        object number = AhkValueOps.ToNumberValue(value);
        if (number is long l)
            return l == long.MinValue ? (double)long.MaxValue + 1 : Math.Abs(l);
        return Math.Abs((double)number);
    }

    static object Round(object?[] args)
    {
        double value = AhkValueOps.ToDouble(args[0]);
        if (args.Length >= 2)
        {
            int digits = (int)AhkValueOps.ToInteger(args[1]);
            return Math.Round(value, Math.Clamp(digits, 0, 15), MidpointRounding.AwayFromZero);
        }
        return (long)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    static object MinMax(object?[] args, bool isMax)
    {
        object? best = null;
        double bestValue = 0;

        foreach (object? argument in args)
        {
            object number = AhkValueOps.ToNumberValue(argument);
            double value = AhkValueOps.AsDouble(number);
            if (best is null || (isMax ? value > bestValue : value < bestValue))
            {
                best = number;
                bestValue = value;
            }
        }

        return best ?? 0L;
    }

    static long Mod(object?[] args)
    {
        long left = AhkValueOps.ToInteger(args[0]);
        long right = AhkValueOps.ToInteger(args[1]);
        if (right == 0)
            throw new AhkException("Division by zero.");
        return left % right;
    }

    static string Chr(object? value)
    {
        long code = AhkValueOps.ToInteger(value);
        if (code < 0 || code > 0x10FFFF)
            throw new AhkException($"Invalid character code: {code}.");
        return char.ConvertFromUtf32((int)code);
    }

    static long Ord(object? value)
    {
        string text = AhkValueOps.ToStringValue(value);
        if (text.Length == 0)
            return 0;
        return char.ConvertToUtf32(text, 0);
    }

    static string Format(object?[] args)
    {
        string format = AhkValueOps.ToStringValue(args[0]);
        var builder = new StringBuilder(format.Length + 16);
        int nextIndex = 1;

        for (int i = 0; i < format.Length; i++)
        {
            char ch = format[i];
            if (ch == '{')
            {
                if (i + 1 < format.Length && format[i + 1] == '{')
                {
                    builder.Append('{');
                    i++;
                    continue;
                }

                int close = format.IndexOf('}', i + 1);
                if (close < 0)
                    throw new AhkException("Invalid format string: missing closing '}'.");

                string placeholder = format[(i + 1)..close];
                string indexText = placeholder;
                string? formatSpec = null;
                int colon = placeholder.IndexOf(':');
                if (colon >= 0)
                {
                    indexText = placeholder[..colon];
                    formatSpec = placeholder[(colon + 1)..];
                }

                int argumentIndex;
                if (indexText.Length == 0)
                {
                    argumentIndex = nextIndex;
                }
                else if (!int.TryParse(indexText, NumberStyles.None, CultureInfo.InvariantCulture, out argumentIndex) ||
                         argumentIndex < 1)
                {
                    throw new AhkException($"Invalid format argument index \"{indexText}\".");
                }

                if (argumentIndex >= args.Length)
                    throw new AhkException($"Format argument index {argumentIndex} is out of range.");

                nextIndex = argumentIndex + 1;
                builder.Append(FormatValue(args[argumentIndex], formatSpec));
                i = close;
                continue;
            }

            if (ch == '}')
            {
                if (i + 1 < format.Length && format[i + 1] == '}')
                {
                    builder.Append('}');
                    i++;
                    continue;
                }
                throw new AhkException("Invalid format string: unmatched '}'.");
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }

    static string FormatValue(object? value, string? formatSpec)
    {
        if (string.IsNullOrEmpty(formatSpec))
            return AhkValueOps.ToDisplayString(value);

        FormatSpec spec = ParseFormatSpec(formatSpec);
        return value switch
        {
            long integer => FormatInteger(integer, spec),
            double floating => FormatDouble(floating, spec),
            string text => FormatString(text, spec),
            _ => FormatString(AhkValueOps.ToDisplayString(value), spec),
        };
    }

    readonly struct FormatSpec
    {
        public bool LeftAlign { get; init; }
        public bool Plus { get; init; }
        public bool Space { get; init; }
        public bool Alternate { get; init; }
        public bool ZeroPad { get; init; }
        public int Width { get; init; }
        public int Precision { get; init; }
        public char Type { get; init; }
    }

    static FormatSpec ParseFormatSpec(string spec)
    {
        int i = 0;
        bool leftAlign = false;
        bool plus = false;
        bool space = false;
        bool alternate = false;
        bool zeroPad = false;

        while (i < spec.Length)
        {
            switch (spec[i])
            {
                case '-': leftAlign = true; i++; continue;
                case '+': plus = true; i++; continue;
                case ' ': space = true; i++; continue;
                case '#': alternate = true; i++; continue;
                case '0': zeroPad = true; i++; continue;
            }
            break;
        }

        int width = 0;
        while (i < spec.Length && char.IsAsciiDigit(spec[i]))
        {
            width = width * 10 + (spec[i] - '0');
            i++;
        }

        int precision = -1;
        if (i < spec.Length && spec[i] == '.')
        {
            i++;
            precision = 0;
            while (i < spec.Length && char.IsAsciiDigit(spec[i]))
            {
                precision = precision * 10 + (spec[i] - '0');
                i++;
            }
        }

        char type = '\0';
        if (i < spec.Length)
            type = spec[i++];
        if (i != spec.Length)
            throw new AhkException($"Invalid format specifier \"{spec}\".");

        return new FormatSpec
        {
            LeftAlign = leftAlign,
            Plus = plus,
            Space = space,
            Alternate = alternate,
            ZeroPad = zeroPad,
            Width = width,
            Precision = precision,
            Type = type,
        };
    }

    static string FormatInteger(long value, in FormatSpec spec)
    {
        char type = spec.Type == '\0' ? 'd' : spec.Type;
        if (type is 'i' or 'I' or 'D')
            type = 'd';
        else if (type == 'U')
            type = 'u';

        bool precisionGiven = spec.Precision >= 0;
        switch (type)
        {
            case 'd':
            {
                bool negative = value < 0;
                ulong magnitude = negative
                    ? (ulong)(-(value + 1)) + 1
                    : (ulong)value;
                string digits = magnitude == 0 && spec.Precision == 0
                    ? string.Empty
                    : magnitude.ToString(CultureInfo.InvariantCulture);
                if (precisionGiven && spec.Precision > digits.Length)
                    digits = digits.PadLeft(spec.Precision, '0');
                string prefix = negative ? "-" : spec.Plus ? "+" : spec.Space ? " " : string.Empty;
                return ApplyPadding(spec, prefix, digits, allowZeroPad: !precisionGiven);
            }

            case 'u':
            {
                ulong magnitude = unchecked((ulong)value);
                string digits = magnitude == 0 && spec.Precision == 0
                    ? string.Empty
                    : magnitude.ToString(CultureInfo.InvariantCulture);
                if (precisionGiven && spec.Precision > digits.Length)
                    digits = digits.PadLeft(spec.Precision, '0');
                return ApplyPadding(spec, string.Empty, digits, allowZeroPad: !precisionGiven);
            }

            case 'x':
            case 'X':
            {
                ulong magnitude = unchecked((ulong)value);
                string digits = magnitude == 0 && spec.Precision == 0
                    ? string.Empty
                    : magnitude.ToString(type == 'x' ? "x" : "X", CultureInfo.InvariantCulture);
                if (precisionGiven && spec.Precision > digits.Length)
                    digits = digits.PadLeft(spec.Precision, '0');
                string prefix = spec.Alternate && magnitude != 0
                    ? (type == 'x' ? "0x" : "0X")
                    : string.Empty;
                return ApplyPadding(spec, prefix, digits, allowZeroPad: !precisionGiven);
            }

            case 'o':
            {
                ulong magnitude = unchecked((ulong)value);
                string digits = magnitude == 0 && spec.Precision == 0
                    ? string.Empty
                    : ToOctal(magnitude);
                if (precisionGiven && spec.Precision > digits.Length)
                    digits = digits.PadLeft(spec.Precision, '0');
                string prefix = spec.Alternate && !digits.StartsWith('0') ? "0" : string.Empty;
                return ApplyPadding(spec, prefix, digits, allowZeroPad: !precisionGiven);
            }

            case 'c':
                return ApplyPadding(spec, string.Empty, ((char)value).ToString(), allowZeroPad: false);

            case 's':
            case 'S':
                return FormatString(AhkValueOps.ToStringValue(value), spec);

            default:
                throw new AhkException($"Invalid format type \"{type}\".");
        }
    }

    static string FormatDouble(double value, in FormatSpec spec)
    {
        char type = spec.Type == '\0' ? 'g' : spec.Type;
        if (type is 's' or 'S')
            return FormatString(AhkValueOps.ToStringValue(value), spec);
        if (type is 'd' or 'i' or 'I' or 'D' or 'u' or 'U' or 'x' or 'X' or 'o')
            return FormatInteger((long)Math.Truncate(value), spec);

        int precision = spec.Precision >= 0 ? spec.Precision : 6;
        string text;
        switch (type)
        {
            case 'f':
            case 'F':
                text = value.ToString("F" + precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                break;
            case 'e':
            case 'E':
                text = value.ToString((type == 'e' ? "e" : "E") + precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                break;
            case 'g':
            case 'G':
                if (precision == 0)
                    precision = 1;
                text = value.ToString((type == 'g' ? "g" : "G") + precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                break;
            default:
                throw new AhkException($"Invalid format type \"{type}\".");
        }

        string prefix = string.Empty;
        if (text.StartsWith('-'))
        {
            prefix = "-";
            text = text[1..];
        }
        else if (spec.Plus)
        {
            prefix = "+";
        }
        else if (spec.Space)
        {
            prefix = " ";
        }
        return ApplyPadding(spec, prefix, text, allowZeroPad: true);
    }

    static string FormatString(string text, in FormatSpec spec)
    {
        char type = spec.Type == '\0' ? 's' : spec.Type;
        if (type is not ('s' or 'S'))
            throw new AhkException($"Invalid format type \"{spec.Type}\" for a String.");
        if (spec.Precision >= 0 && text.Length > spec.Precision)
            text = text[..spec.Precision];
        return ApplyPadding(spec, string.Empty, text, allowZeroPad: false);
    }

    static string ApplyPadding(in FormatSpec spec, string prefix, string body, bool allowZeroPad)
    {
        int total = prefix.Length + body.Length;
        if (spec.Width <= total)
            return prefix + body;

        int padding = spec.Width - total;
        if (spec.LeftAlign)
            return prefix + body + new string(' ', padding);
        if (spec.ZeroPad && allowZeroPad)
            return prefix + new string('0', padding) + body;
        return new string(' ', padding) + prefix + body;
    }

    static string ToOctal(ulong value)
    {
        if (value == 0)
            return "0";
        Span<char> buffer = stackalloc char[22];
        int pos = buffer.Length;
        while (value != 0)
        {
            buffer[--pos] = (char)('0' + (int)(value & 7));
            value >>= 3;
        }
        return new string(buffer[pos..]);
    }
}
