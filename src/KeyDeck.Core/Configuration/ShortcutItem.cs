using KeyDeck.Core.Apps;

namespace KeyDeck.Core.Configuration;

public sealed class ShortcutItem
{
    public PanelItemKind Kind { get; set; } = PanelItemKind.App;

    public string Name { get; set; } = string.Empty;

    public string TargetPath { get; set; } = string.Empty;

    /// <summary>Stable feature/script id for <see cref="PanelItemKind.Feature"/> or <see cref="PanelItemKind.Script"/>.</summary>
    public string? TargetId { get; set; }

    public string? Arguments { get; set; }

    public string? WorkingDirectory { get; set; }

    /// <summary>Launches App cells elevated by default.</summary>
    public bool RunAsAdmin { get; set; }

    public PanelWindowState WindowState { get; set; } = PanelWindowState.Normal;

    public string? ToolTip { get; set; }

    /// <summary>Optional icon override (exe/dll/ico path) extracted instead of <see cref="TargetPath"/>.</summary>
    public string? IconLocation { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsReference => Kind != PanelItemKind.App;

    public AppEntry ToAppEntry() => new()
    {
        Name = Name,
        SourcePath = TargetPath,
        TargetPath = TargetPath,
        Arguments = Arguments,
        WorkingDirectory = WorkingDirectory,
        IconLocation = IconLocation,
    };
}

public static class ShortcutItemFactory
{
    public static bool TryCreateFromPath(string? rawPath, out ShortcutItem? item)
    {
        item = null;
        if (string.IsNullOrWhiteSpace(rawPath)) return false;

        string path = rawPath.Trim().Trim('"').Trim();
        if (path.Length == 0) return false;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        bool isDirectory = Directory.Exists(fullPath);
        if (!isDirectory && !File.Exists(fullPath)) return false;

        string name = NameFromPath(fullPath, isDirectory);
        string targetPath = fullPath;
        string? arguments = null;
        string? workingDirectory = null;

        if (!isDirectory &&
            fullPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) &&
            ShellLinkReader.TryRead(fullPath, out ShellLinkInfo? link) &&
            link is not null)
        {
            string? resolved = ExpandEnvironment(link.TargetPath);
            if (!string.IsNullOrEmpty(resolved) && (File.Exists(resolved) || Directory.Exists(resolved)))
            {
                targetPath = resolved;
                arguments = string.IsNullOrWhiteSpace(link.Arguments) ? null : link.Arguments;
                workingDirectory = ExpandEnvironment(link.WorkingDirectory);
                if (string.IsNullOrWhiteSpace(workingDirectory))
                    workingDirectory = Path.GetDirectoryName(resolved);
                if (string.IsNullOrWhiteSpace(workingDirectory))
                    workingDirectory = null;
            }
        }

        item = new ShortcutItem
        {
            Name = name,
            TargetPath = targetPath,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
        };
        return true;
    }

    public static string NameFromPath(string path, bool isDirectory)
    {
        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string name = isDirectory
            ? Path.GetFileName(trimmed)
            : Path.GetFileNameWithoutExtension(trimmed);
        if (string.IsNullOrWhiteSpace(name))
            name = Path.GetFileName(trimmed);
        if (string.IsNullOrWhiteSpace(name))
            name = path;
        return name;
    }

    static string? ExpandEnvironment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string expanded = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
        return string.IsNullOrWhiteSpace(expanded) ? null : expanded;
    }
}
