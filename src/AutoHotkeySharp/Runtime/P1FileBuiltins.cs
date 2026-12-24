using System.Text;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P1 file/directory builtins: size, timestamps, attributes, directory copy/move and pickers.
/// </summary>
internal static class P1FileBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("FileGetSize", (context, args) => HandleGetSize(context, args), 1, 2);

        registry.Register("FileGetTime", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            if (!File.Exists(path))
                throw new AhkException($"File not found: \"{path}\"");

            string which = args.Length >= 2 && args[1] is not null
                ? AhkValueOps.ToStringValue(args[1]).Trim().ToUpperInvariant()
                : "M";
            DateTime timestamp = which switch
            {
                "M" or "" => File.GetLastWriteTime(path),
                "C" => File.GetCreationTime(path),
                "A" => File.GetLastAccessTime(path),
                _ => throw new AhkException($"Invalid WhichTime \"{which}\""),
            };

            string? format = AutomationBuiltins.GetOptionalStringArg(args, 2);
            if (string.IsNullOrWhiteSpace(format) ||
                format.Trim().Equals("Y", StringComparison.OrdinalIgnoreCase) ||
                format.Trim().Equals("YYYYMMDDHH24MISS", StringComparison.OrdinalIgnoreCase))
            {
                return AhkTime.FormatStamp(timestamp);
            }

            string trimmedFormat = format.Trim();
            if (trimmedFormat.Equals("Seconds", StringComparison.OrdinalIgnoreCase))
                return new DateTimeOffset(timestamp.ToUniversalTime()).ToUnixTimeSeconds();
            if (trimmedFormat.Equals("Milliseconds", StringComparison.OrdinalIgnoreCase))
                return new DateTimeOffset(timestamp.ToUniversalTime()).ToUnixTimeMilliseconds();
            return AhkTime.Format(timestamp, format);
        }, 1, 3);

        registry.Register("FileSetTime", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string timestampText = args[0] is null ? string.Empty : AhkValueOps.ToStringValue(args[0]);
            DateTime timestamp = AhkTime.Parse(timestampText, context.LineNumber, context.ColumnNumber);
            string pattern = AhkValueOps.ToStringValue(args[1]);
            string which = args.Length >= 3 && args[2] is not null
                ? AhkValueOps.ToStringValue(args[2]).Trim().ToUpperInvariant()
                : "M";
            if (which.Length == 0)
                which = "M";
            if (which is not ("M" or "C" or "A"))
                throw new AhkException($"Invalid WhichTime \"{which}\"");

            List<string> paths = AutomationBuiltins.ExpandPaths(state, pattern, includeDirectories: true);
            if (paths.Count == 0)
                throw new AhkException($"File or directory not found: \"{pattern}\"");

            try
            {
                foreach (string path in paths)
                {
                    switch (which)
                    {
                        case "C":
                            File.SetCreationTime(path, timestamp);
                            break;
                        case "A":
                            File.SetLastAccessTime(path, timestamp);
                            break;
                        default:
                            File.SetLastWriteTime(path, timestamp);
                            break;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new AhkException($"Failed to set file time: {ex.Message}");
            }
            return string.Empty;
        }, 2, 3);

        registry.Register("FileGetAttributes", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            return DescribeAttributes(path);
        }, 1, 1);

        registry.Register("FileSetAttributes", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string attributesText = AhkValueOps.ToStringValue(args[0]);
            string pattern = AhkValueOps.ToStringValue(args[1]);
            List<(FileAttributes Attribute, bool Add)> changes = ParseAttributeChanges(attributesText);
            List<string> paths = AutomationBuiltins.ExpandPaths(state, pattern, includeDirectories: true);
            if (paths.Count == 0)
                throw new AhkException($"File or directory not found: \"{pattern}\"");

            try
            {
                foreach (string path in paths)
                {
                    FileAttributes current = File.GetAttributes(path);
                    foreach ((FileAttributes attribute, bool add) in changes)
                    {
                        if (attribute == FileAttributes.Normal && add)
                            current = (current & ~(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive)) | FileAttributes.Normal;
                        else if (add)
                            current |= attribute;
                        else
                            current &= ~attribute;
                    }
                    File.SetAttributes(path, current);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new AhkException($"Failed to set file attributes: {ex.Message}");
            }
            return string.Empty;
        }, 2, 2);

        registry.Register("DirExist", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            return Directory.Exists(path) ? "D" : string.Empty;
        }, 1, 1);

        registry.Register("DirMove", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string source = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            string destination = state.ResolvePath(AhkValueOps.ToStringValue(args[1]));
            long options = args.Length >= 3 && args[2] is not null ? AhkValueOps.ToInteger(args[2]) : 0;

            if (!Directory.Exists(source))
                throw new AhkException($"Directory not found: \"{source}\"");

            string target;
            if (options == 2 && Directory.Exists(destination))
            {
                string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(source));
                target = Path.Combine(destination, name);
                if (Directory.Exists(target))
                    throw new AhkException($"Destination directory already exists: \"{target}\"");
            }
            else
            {
                target = destination;
                if (Directory.Exists(target))
                {
                    if (options == 1)
                    {
                        try
                        {
                            Directory.Delete(target, recursive: true);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                        {
                            throw new AhkException($"Failed to move directory: {ex.Message}");
                        }
                    }
                    else
                    {
                        throw new AhkException($"Destination directory already exists: \"{target}\"");
                    }
                }
            }

            try
            {
                string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(target));
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);
                Directory.Move(source, target);
            }
            catch (IOException)
            {
                try
                {
                    CopyDirectory(source, target, overwrite: true);
                    Directory.Delete(source, recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    throw new AhkException($"Failed to move directory: {ex.Message}");
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new AhkException($"Failed to move directory: {ex.Message}");
            }
            return string.Empty;
        }, 2, 3);

        registry.Register("DirCopy", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string source = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
            string destination = state.ResolvePath(AhkValueOps.ToStringValue(args[1]));
            bool overwrite = args.Length >= 3 && args[2] is not null && AhkValueOps.IsTruthy(args[2]);

            if (File.Exists(source) && !Directory.Exists(source))
            {
                try
                {
                    string target = Directory.Exists(destination)
                        ? Path.Combine(destination, Path.GetFileName(source))
                        : destination;
                    if (File.Exists(target) && !overwrite)
                        throw new AhkException($"Destination file already exists: \"{target}\"");
                    string? parent = Path.GetDirectoryName(Path.GetFullPath(target));
                    if (!string.IsNullOrEmpty(parent))
                        Directory.CreateDirectory(parent);
                    File.Copy(source, target, overwrite);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    throw new AhkException($"Failed to copy directory: {ex.Message}");
                }
                return string.Empty;
            }

            if (!Directory.Exists(source))
                throw new AhkException($"Directory not found: \"{source}\"");
            if (Directory.Exists(destination) && !overwrite)
                throw new AhkException($"Destination directory already exists: \"{destination}\"");

            try
            {
                CopyDirectory(source, destination, overwrite);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new AhkException($"Failed to copy directory: {ex.Message}");
            }
            return string.Empty;
        }, 2, 3);

        registry.Register("FileSelect", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string options = AutomationBuiltins.GetOptionalStringArg(args, 0) ?? string.Empty;
            string? rootDirectory = ResolveOptionalDirectory(state, AutomationBuiltins.GetOptionalStringArg(args, 1));
            string? title = AutomationBuiltins.GetOptionalStringArg(args, 2);
            string? filter = AutomationBuiltins.GetOptionalStringArg(args, 3);
            IScriptUiHost? ui = context.Options.Ui;

            if (HasFlag(options, 'D'))
            {
                if (ui is null)
                    return string.Empty;
                return ui.ShowFolderSelect(new ScriptFolderSelectRequest
                {
                    Title = title,
                    DefaultDirectory = rootDirectory,
                }) ?? string.Empty;
            }

            if (ui is null)
                return string.Empty;

            bool multiple = HasFlag(options, 'M');
            IReadOnlyList<string> picked = ui.ShowFileSelect(new ScriptFileSelectRequest
            {
                Title = title,
                Filter = filter,
                DefaultDirectory = rootDirectory,
                Multiple = multiple,
                Save = HasFlag(options, 'S'),
            });

            if (!multiple)
                return picked.Count > 0 ? picked[0] : string.Empty;

            var array = new AhkArray();
            foreach (string path in picked)
                array.Push(path);
            return array;
        }, 0, 4);

        registry.Register("DirSelect", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string? rootDirectory = ResolveOptionalDirectory(state, AutomationBuiltins.GetOptionalStringArg(args, 1));
            string? title = AutomationBuiltins.GetOptionalStringArg(args, 2);
            IScriptUiHost? ui = context.Options.Ui;
            if (ui is null)
                return string.Empty;
            return ui.ShowFolderSelect(new ScriptFolderSelectRequest
            {
                Title = title,
                DefaultDirectory = rootDirectory,
            }) ?? string.Empty;
        }, 0, 3);
    }

    static object HandleGetSize(ScriptRuntimeContext context, object?[] args)
    {
        AutomationState state = context.Interpreter.Automation;
        string path = state.ResolvePath(AhkValueOps.ToStringValue(args[0]));
        if (!File.Exists(path))
            throw new AhkException($"File not found: \"{path}\"");

        long size;
        try
        {
            size = new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new AhkException($"Failed to get size of file \"{path}\": {ex.Message}");
        }

        string units = AutomationBuiltins.GetOptionalStringArg(args, 1) ?? "B";
        double divisor = units.Trim().ToUpperInvariant() switch
        {
            "" or "B" => 1d,
            "K" or "KB" => 1024d,
            "M" or "MB" => 1024d * 1024d,
            "G" or "GB" => 1024d * 1024d * 1024d,
            _ => throw new AhkException($"Invalid size unit \"{units}\"."),
        };
        if (divisor == 1d)
            return size;
        return size / divisor;
    }

    static string? ResolveOptionalDirectory(AutomationState state, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        return state.ResolvePath(path);
    }

    static bool HasFlag(string options, char flag)
    {
        foreach (char ch in options)
        {
            if (char.ToUpperInvariant(ch) == flag)
                return true;
        }
        return false;
    }

    static string DescribeAttributes(string path)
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
            if ((attributes & FileAttributes.Compressed) != 0)
                builder.Append('C');
            if ((attributes & FileAttributes.Offline) != 0)
                builder.Append('O');
            if ((attributes & FileAttributes.Temporary) != 0)
                builder.Append('T');
            if ((attributes & FileAttributes.Encrypted) != 0)
                builder.Append('E');
            if ((attributes & FileAttributes.NotContentIndexed) != 0)
                builder.Append('N');
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                builder.Append('L');
            return builder.Length == 0 ? "N" : builder.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    static List<(FileAttributes Attribute, bool Add)> ParseAttributeChanges(string text)
    {
        var changes = new List<(FileAttributes, bool)>();
        bool add = true;
        foreach (char ch in text ?? string.Empty)
        {
            if (char.IsWhiteSpace(ch) || ch == ',')
                continue;
            if (ch == '+')
            {
                add = true;
                continue;
            }
            if (ch == '-')
            {
                add = false;
                continue;
            }

            FileAttributes? attribute = char.ToUpperInvariant(ch) switch
            {
                'R' => FileAttributes.ReadOnly,
                'H' => FileAttributes.Hidden,
                'S' => FileAttributes.System,
                'A' => FileAttributes.Archive,
                'C' => FileAttributes.Compressed,
                'O' => FileAttributes.Offline,
                'T' => FileAttributes.Temporary,
                'E' => FileAttributes.Encrypted,
                'N' => FileAttributes.Normal,
                'L' => FileAttributes.ReparsePoint,
                _ => null,
            };
            if (attribute is FileAttributes value)
                changes.Add((value, add));
        }
        return changes;
    }

    static void CopyDirectory(string source, string destination, bool overwrite)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source))
        {
            string target = Path.Combine(destination, Path.GetFileName(file));
            File.Copy(file, target, overwrite);
        }
        foreach (string child in Directory.EnumerateDirectories(source))
        {
            string target = Path.Combine(destination, Path.GetFileName(child));
            CopyDirectory(child, target, overwrite);
        }
    }
}
