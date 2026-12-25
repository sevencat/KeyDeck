namespace KeyDeck.Core.Features;

/// <summary>Persistence port for group switches; KeyDeck.Storage's FeatureGroupStore implements it over BLite.</summary>
public interface IFeatureGroupState
{
    bool? GetEnabled(string groupId);

    void SetEnabled(string groupId, bool enabled);
}

public sealed class InMemoryFeatureGroupState : IFeatureGroupState
{
    readonly object _sync = new();
    readonly Dictionary<string, bool> _values = new(StringComparer.Ordinal);

    public bool? GetEnabled(string groupId)
    {
        ArgumentException.ThrowIfNullOrEmpty(groupId);
        lock (_sync)
            return _values.TryGetValue(groupId, out bool enabled) ? enabled : null;
    }

    public void SetEnabled(string groupId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrEmpty(groupId);
        lock (_sync)
            _values[groupId] = enabled;
    }
}

/// <summary>
/// Registry of function groups and built-in features. Group switches are cached in memory
/// and written through to <see cref="IFeatureGroupState"/> immediately on change.
/// </summary>
public sealed class FeatureRegistry
{
    readonly IFeatureGroupState _state;
    readonly List<FunctionGroup> _groups = [];
    readonly Dictionary<string, FunctionGroup> _groupById = new(StringComparer.Ordinal);
    readonly List<BuiltinFeature> _features = [];
    readonly Dictionary<string, BuiltinFeature> _featureById = new(StringComparer.Ordinal);
    readonly Dictionary<string, bool> _enabled = new(StringComparer.Ordinal);

    public FeatureRegistry(IFeatureGroupState? state = null)
    {
        _state = state ?? new InMemoryFeatureGroupState();
    }

    public event Action<FunctionGroup, bool>? GroupEnabledChanged;

    public event Action? FeaturesChanged;

    public IReadOnlyList<FunctionGroup> Groups => _groups.OrderBy(group => group.SortOrder).ToArray();

    public IReadOnlyList<BuiltinFeature> Features => _features.ToArray();

    public void RegisterGroup(FunctionGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (string.IsNullOrWhiteSpace(group.Id))
            throw new ArgumentException("Feature group id cannot be empty.", nameof(group));
        if (_groupById.ContainsKey(group.Id))
            throw new ArgumentException($"Feature group '{group.Id}' is already registered.", nameof(group));

        _groups.Add(group);
        _groupById[group.Id] = group;
        bool? stored = _state.GetEnabled(group.Id);
        _enabled[group.Id] = group.IsCore || (stored ?? group.DefaultEnabled);
    }

    public void RegisterFeature(BuiltinFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        if (string.IsNullOrWhiteSpace(feature.Id))
            throw new ArgumentException("Feature id cannot be empty.", nameof(feature));
        if (string.IsNullOrWhiteSpace(feature.GroupId) || !_groupById.ContainsKey(feature.GroupId))
            throw new ArgumentException($"Feature '{feature.Id}' references unknown group '{feature.GroupId}'.", nameof(feature));
        if (_featureById.ContainsKey(feature.Id))
            throw new ArgumentException($"Feature '{feature.Id}' is already registered.", nameof(feature));

        _features.Add(feature);
        _featureById[feature.Id] = feature;
    }

    /// <summary>
    /// Registers a feature or replaces an existing registration in place (same ordering position),
    /// used when script metadata is refreshed from disk.
    /// </summary>
    public void UpsertFeature(BuiltinFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        if (string.IsNullOrWhiteSpace(feature.Id))
            throw new ArgumentException("Feature id cannot be empty.", nameof(feature));
        if (string.IsNullOrWhiteSpace(feature.GroupId) || !_groupById.ContainsKey(feature.GroupId))
            throw new ArgumentException($"Feature '{feature.Id}' references unknown group '{feature.GroupId}'.", nameof(feature));

        if (_featureById.TryGetValue(feature.Id, out BuiltinFeature? existing))
        {
            int index = _features.IndexOf(existing);
            if (index >= 0)
                _features[index] = feature;
            _featureById[feature.Id] = feature;
        }
        else
        {
            _features.Add(feature);
            _featureById[feature.Id] = feature;
        }

        FeaturesChanged?.Invoke();
    }

    public bool RemoveFeature(string featureId)
    {
        ArgumentException.ThrowIfNullOrEmpty(featureId);
        if (!_featureById.Remove(featureId, out BuiltinFeature? existing))
            return false;
        _features.Remove(existing);
        FeaturesChanged?.Invoke();
        return true;
    }

    public bool TryGetGroup(string groupId, out FunctionGroup? group) => _groupById.TryGetValue(groupId, out group);

    public bool TryGetFeature(string featureId, out BuiltinFeature? feature) => _featureById.TryGetValue(featureId, out feature);

    public string? GetGroupName(string groupId) =>
        _groupById.TryGetValue(groupId, out FunctionGroup? group) ? group.Name : null;

    public bool IsGroupEnabled(string groupId)
    {
        if (!_groupById.TryGetValue(groupId, out FunctionGroup? group))
            return false;
        return group.IsCore || (_enabled.TryGetValue(groupId, out bool enabled) ? enabled : group.DefaultEnabled);
    }

    /// <summary>
    /// Persists a group switch and raises <see cref="GroupEnabledChanged"/> when the effective
    /// value changed. Core groups are locked on; returning false when already at the target value.
    /// </summary>
    public bool SetGroupEnabled(string groupId, bool enabled)
    {
        if (!_groupById.TryGetValue(groupId, out FunctionGroup? group))
            throw new ArgumentException($"Unknown feature group '{groupId}'.", nameof(groupId));
        if (group.IsCore)
        {
            if (!enabled)
                throw new InvalidOperationException($"Core feature group '{groupId}' is locked and cannot be disabled.");
            return false;
        }

        bool current = IsGroupEnabled(groupId);
        if (current == enabled)
            return false;

        _state.SetEnabled(groupId, enabled);
        _enabled[groupId] = enabled;
        GroupEnabledChanged?.Invoke(group, enabled);
        return true;
    }

    public bool IsFeatureEnabled(BuiltinFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        return IsGroupEnabled(feature.GroupId);
    }

    public IReadOnlyList<BuiltinFeature> GetFeatures(string groupId) =>
        _features.Where(feature => string.Equals(feature.GroupId, groupId, StringComparison.Ordinal)).ToArray();

    public IReadOnlyList<BuiltinFeature> GetEnabledSearchFeatures()
    {
        var result = new List<BuiltinFeature>();
        foreach (FunctionGroup group in _groups.OrderBy(g => g.SortOrder))
        {
            if (!IsGroupEnabled(group.Id))
                continue;
            foreach (BuiltinFeature feature in _features)
            {
                if (feature.SearchEntry && string.Equals(feature.GroupId, group.Id, StringComparison.Ordinal))
                    result.Add(feature);
            }
        }
        return result;
    }

    public Task<bool> ActivateAsync(string featureId, CancellationToken cancellationToken = default) =>
        ActivateAsync(featureId, null, cancellationToken);

    public Task<bool> ActivateAsync(string featureId, IReadOnlyList<string>? arguments, CancellationToken cancellationToken = default)
    {
        if (!_featureById.TryGetValue(featureId, out BuiltinFeature? feature))
            throw new ArgumentException($"Unknown feature '{featureId}'.", nameof(featureId));
        return ActivateAsync(feature, arguments, cancellationToken);
    }

    public Task<bool> ActivateAsync(BuiltinFeature feature, CancellationToken cancellationToken = default) =>
        ActivateAsync(feature, null, cancellationToken);

    public async Task<bool> ActivateAsync(BuiltinFeature feature, IReadOnlyList<string>? arguments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(feature);
        if (!_featureById.ContainsKey(feature.Id))
            throw new ArgumentException($"Feature '{feature.Id}' is not registered.", nameof(feature));
        if (!IsFeatureEnabled(feature) || feature.Activate is null)
            return false;

        _groupById.TryGetValue(feature.GroupId, out FunctionGroup? group);
        await feature.Activate(new FeatureActivationContext(feature, group, cancellationToken, arguments)).ConfigureAwait(false);
        return true;
    }
}
