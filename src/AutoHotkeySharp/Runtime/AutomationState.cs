using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// Per-run automation state shared by builtin functions and builtin variables:
/// title matching mode, coordinate modes, last found window, clipboard fallback and error code.
/// </summary>
internal sealed class AutomationState
{
    readonly Dictionary<string, string> _coordModes = new(StringComparer.OrdinalIgnoreCase);
    string _workingDirectory;
    string _clipboardCache = string.Empty;

    public AutomationState(ScriptOptions options)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        ScriptId = string.IsNullOrWhiteSpace(options.ScriptId) ? "adhoc" : options.ScriptId;
        _workingDirectory = options.WorkingDir ?? string.Empty;
    }

    public ScriptOptions Options { get; }

    /// <summary>Stable script id used for script data/secrets isolation and data directory naming.</summary>
    public string ScriptId { get; }

    /// <summary>1 = starts with, 2 = contains (default in Ahk v2), 3 = exact match.</summary>
    public int TitleMatchMode { get; private set; } = 2;

    public bool TitleMatchModeRegEx { get; private set; }

    public string TitleMatchSpeed { get; private set; } = "Fast";

    public IntPtr LastFoundWindow { get; set; }

    public int LastError { get; set; }

    /// <summary>Delay between keystrokes in milliseconds (stored for compatibility; default 10).</summary>
    public int KeyDelay { get; set; } = 10;

    /// <summary>Duration keys are held down in milliseconds (-1 = default).</summary>
    public int KeyPressDuration { get; set; } = -1;

    /// <summary>Delay between mouse clicks in milliseconds (stored for compatibility; default 10).</summary>
    public int MouseDelay { get; set; } = 10;

    public string WorkingDirectory =>
        string.IsNullOrEmpty(_workingDirectory) ? Environment.CurrentDirectory : _workingDirectory;

    public void SetWorkingDirectory(string path, int line = 0, int column = 0)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new AhkException("Working directory cannot be empty.", line, column);

        string resolved;
        try
        {
            resolved = Path.TrimEndingDirectorySeparator(ResolvePath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new AhkException($"Invalid working directory \"{path}\": {ex.Message}", line, column);
        }

        if (!Directory.Exists(resolved))
            throw new AhkException($"Working directory does not exist: {resolved}", line, column);

        _workingDirectory = resolved;
    }

    public string ResolvePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;
        return Path.IsPathFullyQualified(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(WorkingDirectory, path));
    }

    public string GetCoordMode(string targetType) =>
        _coordModes.TryGetValue(targetType, out string? mode) ? mode : "Client";

    public string SetCoordMode(string? targetType, string? relativeTo)
    {
        string target = (targetType ?? string.Empty).Trim();
        if (!IsKnownCoordTarget(target))
            throw new AhkException($"Invalid CoordMode target type \"{targetType}\".");

        string normalizedTarget = target.ToLowerInvariant();
        string resolved = string.IsNullOrWhiteSpace(relativeTo) ? "Screen" : NormalizeRelativeTo(relativeTo);
        string previous = GetCoordMode(normalizedTarget);
        _coordModes[normalizedTarget] = resolved;
        return previous;
    }

    static bool IsKnownCoordTarget(string target) =>
        target.ToLowerInvariant() is "tooltip" or "pixel" or "mouse" or "caret" or "menu";

    static string NormalizeRelativeTo(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "screen" => "Screen",
            "window" => "Window",
            "client" => "Client",
            _ => throw new AhkException($"Invalid CoordMode relative area \"{value}\"."),
        };
    }

    public string SetTitleMatchSpeed(string speed)
    {
        string previous = TitleMatchSpeed;
        TitleMatchSpeed = speed;
        return previous;
    }

    /// <summary>Sets the title match mode and returns the previous setting (integer 1-3 or "RegEx").</summary>
    public object SetTitleMatchModeFromValue(object? value)
    {
        if (value is string text)
        {
            string trimmed = text.Trim();
            if (trimmed.Equals("RegEx", StringComparison.OrdinalIgnoreCase))
            {
                object previousMode = CurrentModeValue();
                TitleMatchModeRegEx = true;
                return previousMode;
            }
            if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) &&
                parsed is >= 1 and <= 3)
            {
                return ApplyMatchMode((int)parsed);
            }
            throw new AhkException($"Invalid title match mode \"{text}\".");
        }

        if (value is long integer && integer is >= 1 and <= 3)
            return ApplyMatchMode((int)integer);

        if (value is double floating && floating is >= 1 and <= 3 && Math.Truncate(floating) == floating)
            return ApplyMatchMode((int)floating);

        throw new AhkException($"Invalid title match mode \"{AhkValueOps.ToDisplayString(value)}\".");
    }

    object ApplyMatchMode(int mode)
    {
        object previous = CurrentModeValue();
        TitleMatchMode = mode;
        TitleMatchModeRegEx = false;
        return previous;
    }

    object CurrentModeValue() => TitleMatchModeRegEx ? "RegEx" : (long)TitleMatchMode;

    /// <summary>Window title/class/exe matching honoring <c>SetTitleMatchMode</c> (case-sensitive by default).</summary>
    public bool TitleMatches(string actual, string pattern, bool ignoreCase = false)
    {
        if (TitleMatchModeRegEx)
        {
            try
            {
                return Regex.IsMatch(actual, pattern, ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);
            }
            catch (ArgumentException ex)
            {
                throw new AhkException($"Invalid regular expression \"{pattern}\": {ex.Message}");
            }
        }

        StringComparison comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return TitleMatchMode switch
        {
            1 => actual.StartsWith(pattern, comparison),
            3 => actual.Equals(pattern, comparison),
            _ => actual.Contains(pattern, comparison),
        };
    }

    public string GetClipboard()
    {
        string? native = NativeMethods.TryGetClipboardText();
        if (native is not null)
        {
            _clipboardCache = native;
            return native;
        }
        return _clipboardCache;
    }

    public void SetClipboard(string text)
    {
        _clipboardCache = text ?? string.Empty;
        NativeMethods.TrySetClipboardText(_clipboardCache);
    }

    public void CaptureLastError() => LastError = Marshal.GetLastPInvokeError();

    /// <summary><c>%LocalAppData%\KeyDeck\ScriptData\&lt;scriptId&gt;\</c>, created on demand.</summary>
    public string ScriptDataDirectory
    {
        get
        {
            string baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(baseDirectory))
                baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string directory = Path.Combine(baseDirectory, "KeyDeck", "ScriptData", SanitizeFileName(ScriptId));
            try
            {
                Directory.CreateDirectory(directory);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            return Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar;
        }
    }

    static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var characters = name.ToCharArray();
        for (int i = 0; i < characters.Length; i++)
        {
            if (Array.IndexOf(invalid, characters[i]) >= 0)
                characters[i] = '_';
        }
        return new string(characters);
    }
}

internal static class AutomationVariables
{
    public static bool TryGet(Interpreter interpreter, string name, out object? value)
    {
        AutomationState state = interpreter.Automation;
        ScriptOptions options = interpreter.Options;

        switch (name.ToLowerInvariant())
        {
            case "a_now":
                value = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                return true;
            case "a_tickcount":
                value = Environment.TickCount64;
                return true;
            case "a_scriptname":
                value = options.ScriptName;
                return true;
            case "a_scriptdir":
                value = options.ScriptDir;
                return true;
            case "a_workingdir":
                value = state.WorkingDirectory;
                return true;
            case "a_mydocuments":
                value = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                return true;
            case "a_appdata":
                value = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return true;
            case "a_temp":
                value = Environment.GetEnvironmentVariable("TEMP") ?? Path.GetTempPath();
                return true;
            case "a_windir":
                value = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                return true;
            case "a_programfiles":
                value = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return true;
            case "a_username":
                value = Environment.UserName;
                return true;
            case "a_computername":
                value = Environment.MachineName;
                return true;
            case "a_isadmin":
                value = NativeMethods.IsAdmin() ? 1L : 0L;
                return true;
            case "a_screenwidth":
                value = (long)NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSCREEN);
                return true;
            case "a_screenheight":
                value = (long)NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSCREEN);
                return true;
            case "a_clipboard":
                value = state.GetClipboard();
                return true;
            case "a_lasterror":
                value = (long)state.LastError;
                return true;
            case "a_linenumber":
                value = (long)interpreter.CurrentLine;
                return true;
            case "a_index":
                value = interpreter.CurrentLoopIndex;
                return true;
            case "a_scriptdatadir":
                value = state.ScriptDataDirectory;
                return true;
            case "a_args":
            {
                var args = new AhkArray();
                if (options.Args is not null)
                {
                    foreach (string argument in options.Args)
                        args.Push(argument ?? string.Empty);
                }
                value = args;
                return true;
            }
            default:
                value = null;
                return false;
        }
    }

    public static bool TrySet(Interpreter interpreter, string name, object? value, int line, int column)
    {
        AutomationState state = interpreter.Automation;
        if (name.Equals("A_WorkingDir", StringComparison.OrdinalIgnoreCase))
        {
            state.SetWorkingDirectory(AhkValueOps.ToStringValue(value, line, column), line, column);
            return true;
        }
        if (name.Equals("A_Clipboard", StringComparison.OrdinalIgnoreCase))
        {
            state.SetClipboard(AhkValueOps.ToStringValue(value, line, column));
            return true;
        }
        if (name.Equals("A_LastError", StringComparison.OrdinalIgnoreCase))
        {
            state.LastError = (int)AhkValueOps.ToInteger(value, line, column);
            return true;
        }
        return false;
    }
}
