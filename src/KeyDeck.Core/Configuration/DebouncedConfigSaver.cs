using System.Diagnostics;

namespace KeyDeck.Core.Configuration;

/// <summary>Coalesces configuration writes and persists the latest snapshot after a delay.</summary>
public sealed class DebouncedConfigSaver : IDisposable
{
    readonly IConfigStore _store;
    readonly TimeSpan _delay;
    readonly object _gate = new();
    Timer? _timer;
    string? _pendingJson;
    bool _disposed;

    public DebouncedConfigSaver(IConfigStore store, TimeSpan? delay = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _delay = delay ?? TimeSpan.FromMilliseconds(500);
        if (_delay < TimeSpan.Zero) _delay = TimeSpan.Zero;
    }

    public bool HasPending
    {
        get
        {
            lock (_gate) return _pendingJson is not null;
        }
    }

    public void Schedule(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        string json = _store.Serialize(config);
        lock (_gate)
        {
            if (_disposed) return;
            _pendingJson = json;
            _timer ??= new Timer(static state => ((DebouncedConfigSaver)state!).Flush(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Flush()
    {
        lock (_gate)
        {
            if (_pendingJson is null) return;
            string json = _pendingJson;
            _pendingJson = null;
            _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            TryWrite(json);
        }
    }

    public void Dispose()
    {
        Timer? timer;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_pendingJson is not null)
            {
                string json = _pendingJson;
                _pendingJson = null;
                TryWrite(json);
            }
            timer = _timer;
            _timer = null;
        }
        timer?.Dispose();
    }

    void TryWrite(string json)
    {
        try
        {
            _store.SaveJson(json);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning($"KeyDeck: failed to persist configuration: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
