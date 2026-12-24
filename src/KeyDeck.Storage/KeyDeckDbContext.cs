using BLite.Core;
using BLite.Core.Collections;
using BLite.Core.Metadata;
using KeyDeck.Storage.Records;

namespace KeyDeck.Storage;

/// <summary>BLite typed context; all mappers are generated at compile time (no runtime reflection).</summary>
public partial class KeyDeckDbContext : DocumentDbContext
{
    public DocumentCollection<string, ConfigRecord> Config { get; set; } = null!;

    public DocumentCollection<string, AppSettingRecord> AppSettings { get; set; } = null!;

    public DocumentCollection<string, FeatureGroupRecord> FeatureGroups { get; set; } = null!;

    public DocumentCollection<string, ScriptRecord> Scripts { get; set; } = null!;

    public DocumentCollection<string, ScriptDataRecord> ScriptData { get; set; } = null!;

    public DocumentCollection<string, SecretRecord> Secrets { get; set; } = null!;

    public DocumentCollection<string, AiSessionRecord> AiSessions { get; set; } = null!;

    public DocumentCollection<string, AiMessageRecord> AiMessages { get; set; } = null!;

    public KeyDeckDbContext(string databasePath)
        : base(databasePath)
    {
        InitializeCollections();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConfigRecord>().ToCollection("Config");
        modelBuilder.Entity<AppSettingRecord>().ToCollection("AppSettings");
        modelBuilder.Entity<FeatureGroupRecord>().ToCollection("FeatureGroups");
        modelBuilder.Entity<ScriptRecord>().ToCollection("Scripts");
        modelBuilder.Entity<ScriptDataRecord>().ToCollection("ScriptData");
        modelBuilder.Entity<SecretRecord>().ToCollection("Secrets");
        modelBuilder.Entity<AiSessionRecord>().ToCollection("AiSessions");
        modelBuilder.Entity<AiMessageRecord>().ToCollection("AiMessages");

        // Composite primary keys (see RecordKeys) already guarantee uniqueness for ScriptData and Secrets;
        // BLite 5.4.1 misreports unique secondary-index violations when UpsertAsync updates an existing row.
        modelBuilder.Entity<AiMessageRecord>()
            .HasIndex(message => message.SessionId);
    }
}
