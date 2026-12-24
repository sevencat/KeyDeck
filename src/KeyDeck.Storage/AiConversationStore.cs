using KeyDeck.Storage.Records;

namespace KeyDeck.Storage;

/// <summary>AI chat sessions and messages persistence.</summary>
public sealed class AiConversationStore
{
    readonly KeyDeckDatabase _database;

    internal AiConversationStore(KeyDeckDatabase database) => _database = database;

    public string SaveSession(AiSessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        long now = StorageTimestamps.NowMs();
        if (string.IsNullOrWhiteSpace(session.Id)) session.Id = Guid.NewGuid().ToString("N");
        if (session.CreatedAt <= 0) session.CreatedAt = now;
        session.UpdatedAt = now;
        SyncWait.Get(_database.Context.AiSessions.UpsertAsync(session));
        return session.Id;
    }

    public AiSessionRecord? GetSession(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return SyncWait.Get(_database.Context.AiSessions.FindByIdAsync(id));
    }

    public IReadOnlyList<AiSessionRecord> ListSessions() =>
        SyncWait.ToList(_database.Context.AiSessions.FindAllAsync(CancellationToken.None))
            .OrderByDescending(session => session.UpdatedAt)
            .ThenBy(session => session.Id, StringComparer.Ordinal)
            .ToList();

    public bool DeleteSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        bool deletedSession = SyncWait.Get(_database.Context.AiSessions.DeleteAsync(sessionId));
        int deletedMessages = DeleteMessages(sessionId);
        return deletedSession || deletedMessages > 0;
    }

    public string AddMessage(AiMessageRecord message)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrEmpty(message.SessionId);
        if (string.IsNullOrWhiteSpace(message.Id)) message.Id = Guid.NewGuid().ToString("N");
        if (message.CreatedAt <= 0) message.CreatedAt = StorageTimestamps.NowMs();
        SyncWait.Get(_database.Context.AiMessages.UpsertAsync(message));
        return message.Id;
    }

    public bool DeleteMessage(string messageId)
    {
        ArgumentException.ThrowIfNullOrEmpty(messageId);
        return SyncWait.Get(_database.Context.AiMessages.DeleteAsync(messageId));
    }

    public IReadOnlyList<AiMessageRecord> ListMessages(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        return SyncWait.ToList(_database.Context.AiMessages.FindAllAsync(CancellationToken.None))
            .Where(message => string.Equals(message.SessionId, sessionId, StringComparison.Ordinal))
            .OrderBy(message => message.CreatedAt)
            .ThenBy(message => message.Id, StringComparer.Ordinal)
            .ToList();
    }

    public int DeleteMessages(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        var messages = SyncWait.ToList(_database.Context.AiMessages.FindAllAsync(CancellationToken.None))
            .Where(message => string.Equals(message.SessionId, sessionId, StringComparison.Ordinal))
            .ToList();
        int removed = 0;
        var collection = _database.Context.AiMessages;
        foreach (AiMessageRecord message in messages)
        {
            if (SyncWait.Get(collection.DeleteAsync(message.Id)))
                removed++;
        }

        return removed;
    }
}
