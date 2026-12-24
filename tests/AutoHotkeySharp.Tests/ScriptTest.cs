using System.Globalization;
using AHK;

namespace AutoHotkeySharp.Tests;

internal static class ScriptTest
{
    public static object? Run(string source, ScriptOptions? options = null) =>
        new ScriptEngine().Run(source, options).ReturnValue;

    public static long RunInt(string source, ScriptOptions? options = null) =>
        Convert.ToInt64(Run(source, options), CultureInfo.InvariantCulture);

    public static double RunDouble(string source, ScriptOptions? options = null) =>
        Convert.ToDouble(Run(source, options), CultureInfo.InvariantCulture);

    public static string RunString(string source, ScriptOptions? options = null) =>
        Convert.ToString(Run(source, options), CultureInfo.InvariantCulture) ?? string.Empty;
}
