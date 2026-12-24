namespace KeyDeck.Core.Apps;

public sealed record ShellLinkInfo
{
    public string TargetPath { get; init; } = string.Empty;
    public string Arguments { get; init; } = string.Empty;
    public string WorkingDirectory { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string RelativePath { get; init; } = string.Empty;
    public string IconLocation { get; init; } = string.Empty;
    public int IconIndex { get; init; }
}
