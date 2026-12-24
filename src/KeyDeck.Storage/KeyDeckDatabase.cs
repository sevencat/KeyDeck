using System.Diagnostics;
using BLite.Core;
using KeyDeck.Storage.Records;

namespace KeyDeck.Storage;

/// <summary>
/// Owns the single BLite database file (%LocalAppData%\KeyDeck\keydeck.blite) and exposes
/// typed stores for every collection. Opening is lazy so corrupted files can be recovered.
/// </summary>
public sealed class KeyDeckDatabase : IDisposable
{
    public const string DatabaseFileName = "keydeck.blite";
    public const int CurrentSchemaVersion = 1;
    public const string SchemaVersionKey = "schema.version";

    readonly object _sync = new();
    KeyDeckDbContext? _context;
    bool _disposed;

    public KeyDeckDatabase(string? directoryPath = null)
    {
        DirectoryPath = string.IsNullOrWhiteSpace(directoryPath) ? DefaultDirectory : directoryPath;
        DatabasePath = Path.Combine(DirectoryPath, DatabaseFileName);
        AppSettings = new AppSettingsStore(this);
        FeatureGroups = new FeatureGroupStore(this);
        Scripts = new ScriptStore(this);
        ScriptData = new ScriptDataStore(this);
        Secrets = new SecretStore(this);
        Ai = new AiConversationStore(this);
    }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeyDeck");

    public string DirectoryPath { get; }

    public string DatabasePath { get; }

    public string BackupPath => DatabasePath + ".bak";

    public string CorruptPath => DatabasePath + ".corrupt";

    public string LegacyConfigPath => Path.Combine(DirectoryPath, "panels.json");

    public AppSettingsStore AppSettings { get; }

    public FeatureGroupStore FeatureGroups { get; }

    public ScriptStore Scripts { get; }

    public ScriptDataStore ScriptData { get; }

    public SecretStore Secrets { get; }

    public AiConversationStore Ai { get; }

    /// <summary>Opens the database on demand and returns the typed BLite context.</summary>
    public KeyDeckDbContext Context
    {
        get
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _context ??= OpenContext();
            }
        }
    }

    KeyDeckDbContext OpenContext()
    {
        Directory.CreateDirectory(DirectoryPath);
        bool existed = File.Exists(DatabasePath);
        var context = new KeyDeckDbContext(DatabasePath);
        try
        {
            if (NeedsSchemaUpgrade(context, existed))
            {
                // BLite keeps the database file locked while open, so checkpoint, close, copy, then reopen.
                SyncWait.Get(context.CheckpointAsync(CancellationToken.None));
                context.Dispose();
                BackupClosedDatabaseFile();
                context = new KeyDeckDbContext(DatabasePath);
            }

            WriteSchemaVersion(context);
            return context;
        }
        catch
        {
            try
            {
                context.Dispose();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Trace.TraceWarning($"KeyDeck: failed to close database after open error: {ex.Message}");
            }

            throw;
        }
    }

    static bool NeedsSchemaUpgrade(KeyDeckDbContext context, bool databaseExisted)
    {
        AppSettingRecord? recorded = SyncWait.Get(context.AppSettings.FindByIdAsync(SchemaVersionKey));
        int storedVersion = recorded is not null && int.TryParse(recorded.ValueJson, out int parsed) ? parsed : 0;
        return storedVersion < CurrentSchemaVersion && databaseExisted;
    }

    void WriteSchemaVersion(KeyDeckDbContext context)
    {
        AppSettingRecord? recorded = SyncWait.Get(context.AppSettings.FindByIdAsync(SchemaVersionKey));
        int storedVersion = recorded is not null && int.TryParse(recorded.ValueJson, out int parsed) ? parsed : 0;
        if (storedVersion >= CurrentSchemaVersion) return;

        SyncWait.Get(context.AppSettings.UpsertAsync(new AppSettingRecord
        {
            Id = SchemaVersionKey,
            ValueJson = CurrentSchemaVersion.ToString(),
            UpdatedAt = StorageTimestamps.NowMs(),
        }));
    }

    void BackupClosedDatabaseFile()
    {
        try
        {
            File.Copy(DatabasePath, BackupPath, overwrite: true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning($"KeyDeck: failed to back up database before migration: {ex.Message}");
        }
    }

    /// <summary>Closes a broken database context and moves the damaged files aside so a fresh file can be created.</summary>
    internal void ResetAfterCorruption()
    {
        lock (_sync)
        {
            if (_disposed) return;

            if (_context is not null)
            {
                try
                {
                    _context.Dispose();
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Trace.TraceWarning($"KeyDeck: failed to close corrupted database: {ex.Message}");
                }

                _context = null;
            }

            TryMoveAside(DatabasePath, CorruptPath);
            TryMoveAside(DatabasePath + ".wal", CorruptPath + ".wal");
            try
            {
                if (File.Exists(DatabasePath + ".wal-shm"))
                    File.Delete(DatabasePath + ".wal-shm");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning($"KeyDeck: failed to remove stale wal-shm: {ex.Message}");
            }
        }
    }

    static void TryMoveAside(string source, string target)
    {
        try
        {
            if (!File.Exists(source)) return;
            File.Move(source, target, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"KeyDeck: failed to move '{source}' aside: {ex.Message}");
        }
    }

    public void Dispose()
    {
        KeyDeckDbContext? context;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            context = _context;
            _context = null;
        }

        try
        {
            context?.Dispose();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning($"KeyDeck: failed to dispose database: {ex.Message}");
        }
    }
}
