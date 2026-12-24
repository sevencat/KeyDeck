namespace KeyDeck.Core.Apps;

public sealed class AppEntry
{
    public required string Name { get; init; }

    /// <summary>Path of the scanned file (.lnk or .exe).</summary>
    public required string SourcePath { get; init; }

    /// <summary>Resolved executable path for a shortcut, or the exe path itself. Null for unresolved shortcuts.</summary>
    public string? TargetPath { get; init; }

    public string? Arguments { get; init; }

    public string? WorkingDirectory { get; init; }

    public string? Description { get; init; }

    public string? IconLocation { get; init; }

    public bool IsShortcut => SourcePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);

    public string ExecutablePath => string.IsNullOrEmpty(TargetPath) ? SourcePath : TargetPath;

    public string ParentDirectory => Path.GetDirectoryName(SourcePath) ?? string.Empty;
}
