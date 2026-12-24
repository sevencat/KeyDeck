using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P0 automation builtins: files/Recycle Bin, process/run, keyboard/mouse forwarding,
/// interaction (MsgBox/ToolTip), environment and script data/secrets.
/// </summary>
internal static unsafe class AutomationBuiltins
{
    static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static void Register(BuiltinFunctionRegistry registry)
    {
        RegisterFileFunctions(registry);
        RegisterProcessFunctions(registry);
        RegisterInputFunctions(registry);
        RegisterInteractionFunctions(registry);
        RegisterEnvironmentFunctions(registry);
        RegisterDataFunctions(registry);
        WindowAutomation.Register(registry);
        P1FileBuiltins.Register(registry);
        P1RegistryBuiltins.Register(registry);
        P1ProcessBuiltins.Register(registry);
        ControlBuiltins.Register(registry);
        P1InputBuiltins.Register(registry);
    }

    static void RegisterFileFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("FileExist", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string pattern = AhkValueOps.ToStringValue(args[0]);
            string resolved = ResolveFilePattern(state, pattern);
            if (HasWildcard(resolved))
            {
                List<string> matches = ExpandPaths(state, pattern, includeDirectories: true);
                return matches.Count > 0 ? GetAttributeString(matches[0]) : string.Empty;
            }
            return GetAttributeString(resolved);
        }, 1, 1);

        registry.Register("FileDelete", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string pattern = AhkValueOps.ToStringValue(args[0]);
            foreach (string file in ExpandPaths(state, pattern, includeDirectories: false))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new AhkException($"Failed to delete file \"{file}\": {ex.Message}");
                }
            }
            return string.Empty;
        }, 1, 1);

        registry.Register("FileRecycle", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string pattern = AhkValueOps.ToStringValue(args[0]);
            List<string> paths = ExpandPaths(state, pattern, includeDirectories: true);
            if (paths.Count == 0)
                return string.Empty;
            int result = NativeMethods.RecyclePaths(paths);
            if (result != 0)
                throw new AhkException($"Failed to recycle \"{pattern}\" (error {result}).");
            return string.Empty;
        }, 1, 1);

        registry.Register("FileRecycleEmpty", (context, args) =>
        {
            string? drive = args.Length >= 1 && args[0] is not null
                ? AhkValueOps.ToStringValue(args[0])
                : null;
            int result = NativeMethods.EmptyRecycleBin(drive);
            if (result < 0)
                throw new AhkException($"Failed to empty the Recycle Bin (0x{result:X8}).");
            return string.Empty;
        }, 0, 1);

        registry.Register("FileCopy", (context, args) => CopyOrMove(context, args, move: false), 2, 3);
        registry.Register("FileMove", (context, args) => CopyOrMove(context, args, move: true), 2, 3);

        registry.Register("FileRead", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            if (!File.Exists(path))
                throw new AhkException($"Failed to open file \"{path}\" for reading.");
            try
            {
                string content = File.ReadAllText(path);
                if (args.Length >= 2 && args[1] is not null)
                {
                    string options = AhkValueOps.ToStringValue(args[1]).Trim();
                    if (options.Length > 1 && (options[0] is 'm' or 'M') &&
                        int.TryParse(options.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxChars) &&
                        maxChars >= 0 && content.Length > maxChars)
                    {
                        content = content[..maxChars];
                    }
                }
                return content;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                throw new AhkException($"Failed to read file \"{path}\": {ex.Message}");
            }
        }, 1, 2);

        registry.Register("FileAppend", (context, args) =>
        {
            string text = AhkValueOps.ToStringValue(args[0]);
            if (args.Length < 2 || args[1] is null)
                return string.Empty;
            string fileArgument = AhkValueOps.ToStringValue(args[1]);
            if (string.IsNullOrWhiteSpace(fileArgument))
                return string.Empty;

            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(fileArgument);
            try
            {
                File.AppendAllText(path, text, Utf8NoBom);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                throw new AhkException($"Failed to append to file \"{path}\": {ex.Message}");
            }
            return string.Empty;
        }, 1, 4);

        registry.Register("DirCreate", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new AhkException($"Failed to create directory \"{path}\": {ex.Message}");
            }
            return string.Empty;
        }, 1, 1);

        registry.Register("DirDelete", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            bool recurse = args.Length >= 2 && args[1] is not null && AhkValueOps.IsTruthy(args[1]);
            if (!Directory.Exists(path))
                return string.Empty;
            try
            {
                Directory.Delete(path, recurse);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new AhkException($"Failed to delete directory \"{path}\": {ex.Message}");
            }
            return string.Empty;
        }, 1, 2);

        registry.Register("SetWorkingDir", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            state.SetWorkingDirectory(AhkValueOps.ToStringValue(args[0]), context.LineNumber, context.ColumnNumber);
            return string.Empty;
        }, 1, 1);
    }

    static void RegisterProcessFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("Run", (context, args) =>
        {
            ProcessStartInfo info = CreateStartInfo(context.Interpreter.Automation, args);
            try
            {
                using Process? process = Process.Start(info);
                return process is null ? 0L : (long)process.Id;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                throw new AhkException($"Failed to run \"{args[0]}\": {ex.Message}");
            }
        }, 1, 3);

        registry.Register("RunWait", (context, args) =>
        {
            ProcessStartInfo info = CreateStartInfo(context.Interpreter.Automation, args);
            try
            {
                using Process? process = Process.Start(info);
                if (process is null)
                    return 0L;
                while (!process.WaitForExit(50))
                    context.CancellationToken.ThrowIfCancellationRequested();
                return (long)process.ExitCode;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                throw new AhkException($"Failed to run \"{args[0]}\": {ex.Message}");
            }
        }, 1, 3);

        registry.Register("Sleep", (context, args) =>
        {
            long delay = AhkValueOps.ToInteger(args[0]);
            context.Interpreter.SleepWithPump((int)Math.Clamp(delay, 0, int.MaxValue));
            return string.Empty;
        }, 1, 1);

        AhkBuiltinFunction exit = (_, args) =>
        {
            int code = args.Length >= 1 ? (int)AhkValueOps.ToInteger(args[0]) : 0;
            throw new ExitAppSignal(code);
        };
        registry.Register("ExitApp", exit, 0, 1);
        registry.Register("Exit", exit, 0, 1);
    }

    static void RegisterInputFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("Send", (context, args) =>
        {
            string keys = AhkValueOps.ToStringValue(args[0]);
            IScriptInputHost? input = context.Options.Input;
            if (input is not null)
                input.Send(keys);
            else
                NativeInput.Send(keys);
            return string.Empty;
        }, 1, 4);

        registry.Register("SendText", (context, args) =>
        {
            string text = AhkValueOps.ToStringValue(args[0]);
            IScriptInputHost? input = context.Options.Input;
            if (input is not null)
                input.SendText(text);
            else
                NativeInput.SendText(text);
            return string.Empty;
        }, 1, 3);

        registry.Register("Click", (context, args) => HandleClick(context, args), 0, 5);

        registry.Register("MouseMove", (context, args) =>
        {
            long x = AhkValueOps.ToInteger(args[0]);
            long y = AhkValueOps.ToInteger(args[1]);
            int speed = 2;
            if (args.Length >= 3 && args[2] is not null && !(args[2] is string blank && string.IsNullOrWhiteSpace(blank)))
                speed = (int)AhkValueOps.ToInteger(args[2]);
            bool relative = false;
            if (args.Length >= 4 && args[3] is not null)
            {
                string relativeFlag = AhkValueOps.ToStringValue(args[3]).Trim();
                relative = relativeFlag.StartsWith("R", StringComparison.OrdinalIgnoreCase);
            }

            IScriptInputHost? input = context.Options.Input;
            if (input is not null)
                input.MouseMove(x, y, speed, relative);
            else
                NativeInput.MouseMove(context.Interpreter.Automation, x, y, speed, relative);
            return string.Empty;
        }, 2, 4);

        registry.Register("CoordMode", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string target = AhkValueOps.ToStringValue(args[0]);
            string? relativeTo = args.Length >= 2 && args[1] is not null
                ? AhkValueOps.ToStringValue(args[1])
                : null;

            string previous = state.SetCoordMode(target, relativeTo);
            string normalizedTarget = target.Trim().ToLowerInvariant();
            context.Options.Input?.SetCoordMode(normalizedTarget, state.GetCoordMode(normalizedTarget));
            return previous;
        }, 1, 2);
    }

    static void RegisterInteractionFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("MsgBox", (context, args) =>
        {
            string text = GetOptionalStringArg(args, 0) ?? string.Empty;
            string? title = GetOptionalStringArg(args, 1);
            string? options = GetOptionalStringArg(args, 2);
            int? timeoutSeconds = null;
            if (args.Length >= 4 && args[3] is not null && !(args[3] is string blank && string.IsNullOrWhiteSpace(blank)))
            {
                double seconds = AhkValueOps.ToDouble(args[3]);
                if (seconds > 0)
                    timeoutSeconds = (int)Math.Ceiling(seconds);
            }

            IScriptUiHost? ui = context.Options.Ui;
            if (ui is null)
                return "OK";
            string result = ui.ShowMessageBox(new ScriptMessageBoxRequest
            {
                Text = text,
                Title = title,
                Options = options,
                TimeoutSeconds = timeoutSeconds,
            });
            return string.IsNullOrEmpty(result) ? "OK" : result;
        }, 0, 4);

        registry.Register("ToolTip", (context, args) =>
        {
            string text = GetOptionalStringArg(args, 0) ?? string.Empty;
            int x = GetOptionalIntArg(args, 1);
            int y = GetOptionalIntArg(args, 2);
            int id = GetOptionalIntArg(args, 3);
            context.Options.Ui?.ShowToolTip(new ScriptToolTipRequest
            {
                Text = text,
                X = x,
                Y = y,
                Id = id,
            });
            return string.Empty;
        }, 0, 4);
    }

    static void RegisterEnvironmentFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("EnvGet", (_, args) =>
        {
            string name = AhkValueOps.ToStringValue(args[0]);
            if (string.IsNullOrEmpty(name))
                return string.Empty;
            return Environment.GetEnvironmentVariable(name) ?? string.Empty;
        }, 1, 1);

        registry.Register("EnvSet", (_, args) =>
        {
            string name = AhkValueOps.ToStringValue(args[0]);
            if (string.IsNullOrEmpty(name))
                return string.Empty;
            string? value = args.Length >= 2 && args[1] is not null
                ? AhkValueOps.ToStringValue(args[1])
                : null;
            if (string.IsNullOrEmpty(value))
                Environment.SetEnvironmentVariable(name, null);
            else
                Environment.SetEnvironmentVariable(name, value);
            return string.Empty;
        }, 1, 2);
    }

    static void RegisterDataFunctions(BuiltinFunctionRegistry registry)
    {
        registry.Register("DataRead", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IScriptDataStore store = RequireDataStore(context);
            string key = AhkValueOps.ToStringValue(args[0]);
            string? stored = store.Read(state.ScriptId, key);
            if (stored is null)
                return args.Length >= 2 ? args[1] : string.Empty;
            return AhkJson.Deserialize(stored);
        }, 1, 2);

        registry.Register("DataWrite", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IScriptDataStore store = RequireDataStore(context);
            string key = AhkValueOps.ToStringValue(args[0]);
            object? value = args.Length >= 2 ? args[1] : string.Empty;
            store.Write(state.ScriptId, key, AhkJson.Serialize(value));
            return string.Empty;
        }, 1, 2);

        registry.Register("DataDelete", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IScriptDataStore store = RequireDataStore(context);
            store.Delete(state.ScriptId, AhkValueOps.ToStringValue(args[0]));
            return string.Empty;
        }, 1, 1);

        registry.Register("SecretRead", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            ISecretStore store = RequireSecretStore(context);
            string name = AhkValueOps.ToStringValue(args[0]);
            return store.Read("script", state.ScriptId, name) ?? string.Empty;
        }, 1, 1);

        registry.Register("SecretWrite", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            ISecretStore store = RequireSecretStore(context);
            string name = AhkValueOps.ToStringValue(args[0]);
            string value = AhkValueOps.ToStringValue(args[1]);
            store.Write("script", state.ScriptId, name, value);
            return string.Empty;
        }, 2, 2);

        registry.Register("SecretDelete", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            ISecretStore store = RequireSecretStore(context);
            string name = AhkValueOps.ToStringValue(args[0]);
            store.Delete("script", state.ScriptId, name);
            return string.Empty;
        }, 1, 1);
    }

    static IScriptDataStore RequireDataStore(ScriptRuntimeContext context) =>
        context.Options.Data ?? throw new AhkException(
            "Script data store is not available.",
            context.LineNumber,
            context.ColumnNumber);

    static ISecretStore RequireSecretStore(ScriptRuntimeContext context) =>
        context.Options.Secrets ?? throw new AhkException(
            "Script secret store is not available.",
            context.LineNumber,
            context.ColumnNumber);

    static object HandleClick(ScriptRuntimeContext context, object?[] args)
    {
        string button = "Left";
        var numbers = new List<long>();
        bool relative = false;

        foreach (object? arg in args)
        {
            if (arg is null)
                continue;
            if (arg is long or double)
            {
                numbers.Add(AhkValueOps.ToInteger(arg));
                continue;
            }

            string text = AhkValueOps.ToStringValue(arg);
            foreach (string token in text.Split([' ', '\t', ',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                switch (token.ToUpperInvariant())
                {
                    case "L":
                    case "LEFT":
                        button = "Left";
                        break;
                    case "R":
                    case "RIGHT":
                        button = "Right";
                        break;
                    case "M":
                    case "MIDDLE":
                        button = "Middle";
                        break;
                    case "X1":
                        button = "X1";
                        break;
                    case "X2":
                        button = "X2";
                        break;
                    case "RELATIVE":
                        relative = true;
                        break;
                    case "U":
                    case "UP":
                    case "D":
                    case "DOWN":
                        break;
                    default:
                        if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
                            numbers.Add(number);
                        break;
                }
            }
        }

        long? x = null;
        long? y = null;
        int count = 1;
        if (numbers.Count >= 2)
        {
            x = numbers[0];
            y = numbers[1];
            if (numbers.Count >= 3)
                count = (int)numbers[2];
        }
        else if (numbers.Count == 1)
        {
            count = (int)numbers[0];
        }

        if (count < 1)
            count = 1;

        if (relative && x.HasValue && y.HasValue)
        {
            NativeMethods.POINT current;
            NativeMethods.GetCursorPos(&current);
            x = current.X + x.Value;
            y = current.Y + y.Value;
        }

        IScriptInputHost? input = context.Options.Input;
        if (input is not null)
            input.Click(button, x, y, count);
        else
            NativeInput.Click(context.Interpreter.Automation, button, x, y, count);

        return string.Empty;
    }

    static object CopyOrMove(ScriptRuntimeContext context, object?[] args, bool move)
    {
        AutomationState state = context.Interpreter.Automation;
        string sourcePattern = AhkValueOps.ToStringValue(args[0]);
        string destination = AhkValueOps.ToStringValue(args[1]);
        bool overwrite = args.Length >= 3 && args[2] is not null && AhkValueOps.IsTruthy(args[2]);

        List<string> sources = ExpandPaths(state, sourcePattern, includeDirectories: false);
        if (sources.Count == 0)
            return string.Empty;

        string resolvedDestination = state.ResolvePath(destination);
        bool destinationIsDirectory = HasWildcard(sourcePattern) ||
                                     sources.Count > 1 ||
                                     destination.EndsWith('\\') ||
                                     destination.EndsWith('/') ||
                                     Directory.Exists(resolvedDestination);

        try
        {
            if (destinationIsDirectory && !Directory.Exists(resolvedDestination))
                Directory.CreateDirectory(resolvedDestination);

            foreach (string source in sources)
            {
                string target = destinationIsDirectory
                    ? Path.Combine(resolvedDestination, Path.GetFileName(source))
                    : resolvedDestination;
                if (File.Exists(target) && !overwrite)
                    continue;
                if (move)
                    File.Move(source, target, overwrite);
                else
                    File.Copy(source, target, overwrite);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AhkException($"Failed to {(move ? "move" : "copy")} file: {ex.Message}");
        }

        return string.Empty;
    }

    static ProcessStartInfo CreateStartInfo(AutomationState state, object?[] args)
    {
        string target = AhkValueOps.ToStringValue(args[0]);
        if (string.IsNullOrWhiteSpace(target))
            throw new AhkException("Run requires a non-empty target.");

        (string fileName, string arguments) = SplitCommandLine(state, target);
        string workingDirectory = state.WorkingDirectory;
        if (args.Length >= 3 && args[2] is not null)
        {
            string explicitDirectory = AhkValueOps.ToStringValue(args[2]);
            if (!string.IsNullOrWhiteSpace(explicitDirectory))
                workingDirectory = state.ResolvePath(explicitDirectory);
        }

        var info = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = true,
        };

        if (args.Length >= 2 && args[1] is not null)
        {
            string options = AhkValueOps.ToStringValue(args[1]);
            if (options.Contains("Hide", StringComparison.OrdinalIgnoreCase))
                info.WindowStyle = ProcessWindowStyle.Hidden;
            else if (options.Contains("Min", StringComparison.OrdinalIgnoreCase))
                info.WindowStyle = ProcessWindowStyle.Minimized;
            else if (options.Contains("Max", StringComparison.OrdinalIgnoreCase))
                info.WindowStyle = ProcessWindowStyle.Maximized;
        }

        return info;
    }

    static (string FileName, string Arguments) SplitCommandLine(AutomationState state, string target)
    {
        string trimmed = target.Trim();
        if (trimmed.StartsWith('"'))
        {
            int closing = trimmed.IndexOf('"', 1);
            if (closing > 1)
            {
                string quoted = trimmed[1..closing];
                string rest = trimmed[(closing + 1)..].Trim();
                return (TryResolveExistingFile(state, quoted, out string resolved) ? resolved : quoted, rest);
            }
        }

        if (TryResolveExistingFile(state, trimmed, out string existing))
            return (existing, string.Empty);

        int space = trimmed.IndexOf(' ');
        if (space > 0)
        {
            string first = trimmed[..space];
            string rest = trimmed[(space + 1)..].Trim();
            return (TryResolveExistingFile(state, first, out string firstPath) ? firstPath : first, rest);
        }

        return (trimmed, string.Empty);
    }

    static bool TryResolveExistingFile(AutomationState state, string path, out string resolved)
    {
        resolved = path;
        try
        {
            string candidate = state.ResolvePath(path);
            if (File.Exists(candidate))
            {
                resolved = candidate;
                return true;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
        }
        return false;
    }

    internal static bool HasWildcard(string path) => path.IndexOfAny(['*', '?']) >= 0;

    internal static string ResolveFilePattern(AutomationState state, string pattern)
    {
        if (!HasWildcard(pattern))
            return state.ResolvePath(pattern);

        string combined = Path.IsPathFullyQualified(pattern)
            ? pattern
            : Path.Combine(state.WorkingDirectory, pattern);
        int lastSeparator = combined.LastIndexOfAny(['\\', '/']);
        if (lastSeparator < 0)
            return combined;

        string directory = combined[..lastSeparator];
        string name = combined[(lastSeparator + 1)..];
        try
        {
            directory = Path.GetFullPath(directory);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
        }
        return Path.Combine(directory, name);
    }

    internal static List<string> ExpandPaths(AutomationState state, string pattern, bool includeDirectories)
    {
        var results = new List<string>();
        if (string.IsNullOrWhiteSpace(pattern))
            return results;

        string resolved = ResolveFilePattern(state, pattern);
        if (!HasWildcard(resolved))
        {
            if (File.Exists(resolved) || (includeDirectories && Directory.Exists(resolved)))
                results.Add(resolved);
            return results;
        }

        int lastSeparator = resolved.LastIndexOfAny(['\\', '/']);
        string directory;
        string namePattern;
        if (lastSeparator >= 0)
        {
            directory = resolved[..lastSeparator];
            namePattern = resolved[(lastSeparator + 1)..];
        }
        else
        {
            directory = state.WorkingDirectory;
            namePattern = resolved;
        }

        if (directory.Length == 0)
            directory = Path.GetPathRoot(state.WorkingDirectory) ?? state.WorkingDirectory;
        if (namePattern.Length == 0 || !Directory.Exists(directory))
            return results;

        try
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory, namePattern))
            {
                if (!includeDirectories && Directory.Exists(entry))
                    continue;
                results.Add(entry);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return results;
    }

    internal static string GetAttributeString(string path)
    {
        try
        {
            if (Directory.Exists(path))
                return "D";
            if (!File.Exists(path))
                return string.Empty;

            FileAttributes attributes = File.GetAttributes(path);
            var builder = new StringBuilder();
            if ((attributes & FileAttributes.ReadOnly) != 0)
                builder.Append('R');
            if ((attributes & FileAttributes.Hidden) != 0)
                builder.Append('H');
            if ((attributes & FileAttributes.System) != 0)
                builder.Append('S');
            if ((attributes & FileAttributes.Archive) != 0)
                builder.Append('A');
            if (builder.Length == 0)
                builder.Append('N');
            return builder.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    internal static string? GetOptionalStringArg(object?[] args, int index)
    {
        if (index >= args.Length || args[index] is null)
            return null;
        return AhkValueOps.ToStringValue(args[index]);
    }

    internal static int GetOptionalIntArg(object?[] args, int index)
    {
        if (index >= args.Length || args[index] is null)
            return 0;
        if (args[index] is string text && string.IsNullOrWhiteSpace(text))
            return 0;
        return (int)AhkValueOps.ToInteger(args[index]);
    }
}
