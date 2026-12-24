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
}
