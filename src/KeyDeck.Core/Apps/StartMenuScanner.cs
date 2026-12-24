namespace KeyDeck.Core.Apps;

public static class StartMenuScanner
{
    static readonly EnumerationOptions s_enumerationOptions = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = 0,
    };

    public static IReadOnlyList<string> GetStartMenuDirectories()
    {
        var directories = new List<string>(2);
        AddIfNotEmpty(directories, Environment.GetFolderPath(Environment.SpecialFolder.StartMenu));
        AddIfNotEmpty(directories, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu));
        return directories.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static IReadOnlyList<string> GetStartupDirectories()
    {
        var directories = new List<string>(2);
        AddIfNotEmpty(directories, Environment.GetFolderPath(Environment.SpecialFolder.Startup));
        AddIfNotEmpty(directories, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
        return directories.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static IReadOnlyList<AppEntry> ScanStartMenu(bool hideUninstallers = true) =>
        ScanDirectories(GetStartMenuDirectories(), hideUninstallers, GetStartupDirectories());

    public static IReadOnlyList<AppEntry> ScanDirectories(
        IEnumerable<string> directories,
        bool hideUninstallers = true,
        IEnumerable<string>? excludedDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(directories);

        string[] excluded = NormalizeDirectories(excludedDirectories);
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string directory in NormalizeDirectories(directories))
        {
            if (!Directory.Exists(directory)) continue;

            IEnumerable<string> enumerated;
            try
            {
                enumerated = Directory.EnumerateFiles(directory, "*", s_enumerationOptions);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            try
            {
                foreach (string file in enumerated)
                {
                    if (!IsSupportedExtension(file)) continue;
                    if (IsUnderAnyDirectory(file, excluded)) continue;
                    files.Add(Path.GetFullPath(file));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Keep entries discovered before the inaccessible directory.
            }
        }

        var candidates = new List<AppEntry>();
        foreach (string file in files)
        {
            if (TryCreateEntry(file) is { } entry)
                candidates.Add(entry);
        }

        var unique = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (AppEntry entry in candidates)
        {
            if (hideUninstallers && ShouldHideUninstaller(entry))
                continue;

            string key = entry.ExecutablePath + "\0" + (entry.Arguments ?? string.Empty);
            if (!unique.TryGetValue(key, out AppEntry? existing) ||
                PreferEntry(entry, existing))
            {
                unique[key] = entry;
            }
        }

        return unique.Values
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.SourcePath, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    static void AddIfNotEmpty(List<string> directories, string? directory)
    {
        if (!string.IsNullOrWhiteSpace(directory))
            directories.Add(directory);
    }

    static bool ShouldHideUninstaller(AppEntry entry) =>
        UninstallerFilter.IsUninstaller(entry.SourcePath) ||
        (!entry.IsShortcut ? false : UninstallerFilter.IsUninstaller(entry.TargetPath));

    static bool PreferEntry(AppEntry candidate, AppEntry existing)
    {
        if (candidate.IsShortcut != existing.IsShortcut)
            return candidate.IsShortcut;

        int nameCompare = StringComparer.OrdinalIgnoreCase.Compare(candidate.Name, existing.Name);
        if (nameCompare != 0) return nameCompare < 0;
        return StringComparer.OrdinalIgnoreCase.Compare(candidate.SourcePath, existing.SourcePath) < 0;
    }

    static AppEntry? TryCreateEntry(string path)
    {
        string extension = Path.GetExtension(path);
        if (extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return new AppEntry
            {
                Name = Path.GetFileNameWithoutExtension(path),
                SourcePath = path,
                TargetPath = path,
                WorkingDirectory = Path.GetDirectoryName(path),
            };
        }

        if (!extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            return null;

        if (!ShellLinkReader.TryRead(path, out ShellLinkInfo? link))
            return null;

        string? targetPath = ExpandEnvironment(link.TargetPath);
        if (string.IsNullOrWhiteSpace(targetPath))
            targetPath = TryResolveRelativePath(path, link.RelativePath);

        string? workingDirectory = ExpandEnvironment(link.WorkingDirectory);
        if (string.IsNullOrWhiteSpace(workingDirectory) && !string.IsNullOrEmpty(targetPath))
            workingDirectory = Path.GetDirectoryName(targetPath);
        if (string.IsNullOrWhiteSpace(workingDirectory))
            workingDirectory = null;
        if (string.IsNullOrWhiteSpace(targetPath))
            targetPath = null;

        string name = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(name) && targetPath is not null)
            name = Path.GetFileNameWithoutExtension(targetPath);

        return new AppEntry
        {
            Name = name,
            SourcePath = path,
            TargetPath = targetPath,
            Arguments = string.IsNullOrEmpty(link.Arguments) ? null : link.Arguments,
            WorkingDirectory = workingDirectory,
            Description = string.IsNullOrEmpty(link.Description) ? null : link.Description,
            IconLocation = ExpandEnvironment(link.IconLocation) is { Length: > 0 } icon ? icon : null,
        };
    }

    static string? ExpandEnvironment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string expanded = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
        return string.IsNullOrWhiteSpace(expanded) ? null : expanded;
    }

    static string? TryResolveRelativePath(string shortcutPath, string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;
        try
        {
            string? directory = Path.GetDirectoryName(shortcutPath);
            if (string.IsNullOrEmpty(directory)) return null;
            return Path.GetFullPath(Path.Combine(directory, relativePath));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    static bool IsSupportedExtension(string path)
    {
        string extension = Path.GetExtension(path);
        return extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".exe", StringComparison.OrdinalIgnoreCase);
    }

    static string[] NormalizeDirectories(IEnumerable<string>? directories)
    {
        if (directories is null) return [];

        var result = new List<string>();
        foreach (string? directory in directories)
        {
            if (string.IsNullOrWhiteSpace(directory)) continue;
            try
            {
                result.Add(Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // Ignore invalid directory entries.
            }
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    static bool IsUnderAnyDirectory(string path, string[] directories)
    {
        if (directories.Length == 0) return false;
        string fullPath = Path.GetFullPath(path);
        foreach (string directory in directories)
        {
            if (directory.Length == 0) continue;
            string prefix = directory + Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
