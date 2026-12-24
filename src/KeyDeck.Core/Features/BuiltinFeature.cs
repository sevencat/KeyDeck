using KeyDeck.Core.Search;

namespace KeyDeck.Core.Features;

/// <summary>Built-in feature entry exposed to search and the settings page.</summary>
public sealed class BuiltinFeature
{
    public required string Id { get; init; }

    public required string GroupId { get; init; }

    public required string Name { get; init; }

    public string Description { get; init; } = string.Empty;

    public IReadOnlyList<string> Keywords { get; init; } = [];

    public string Icon { get; init; } = string.Empty;

    /// <summary>When true the feature appears in the unified left search results.</summary>
    public bool SearchEntry { get; init; }

    /// <summary>Result badge category (Feature for built-ins, Ai for AI chat, Script for script entries).</summary>
    public SearchResultKind SearchKind { get; init; } = SearchResultKind.Feature;

    public Func<FeatureActivationContext, Task>? Activate { get; init; }
}

public sealed class FeatureActivationContext
{
    public FeatureActivationContext(BuiltinFeature feature, FunctionGroup? group, CancellationToken cancellationToken = default)
    {
        Feature = feature ?? throw new ArgumentNullException(nameof(feature));
        Group = group;
        CancellationToken = cancellationToken;
    }

    public BuiltinFeature Feature { get; }

    public FunctionGroup? Group { get; }

    public CancellationToken CancellationToken { get; }
}
