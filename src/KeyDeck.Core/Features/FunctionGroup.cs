namespace KeyDeck.Core.Features;

/// <summary>Feature grouping persisted in BLite FeatureGroups (core / scripts / ai / ...).</summary>
public sealed class FunctionGroup
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string Description { get; init; } = string.Empty;

    public bool DefaultEnabled { get; init; } = true;

    public int SortOrder { get; init; }

    /// <summary>Core groups are locked on and cannot be disabled by the user.</summary>
    public bool IsCore { get; init; }
}
