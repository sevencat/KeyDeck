using KeyDeck.Core.Ai;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;

namespace KeyDeck.Ai;

public static class AiChatRoles
{
    public const string System = "system";
    public const string User = "user";
    public const string Assistant = "assistant";
}

/// <summary>Session/message persistence helpers on top of <see cref="AiConversationStore"/>.</summary>
public sealed class AiConversationService
{
    public const string DefaultSessionTitle = "新对话";
    public const int DefaultTitleLength = 24;

    readonly AiConversationStore _store;

    public AiConversationService(AiConversationStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public IReadOnlyList<AiSessionRecord> ListSessions() => _store.ListSessions();

    public AiSessionRecord? GetSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        return _store.GetSession(sessionId);
    }

    public IReadOnlyList<AiMessageRecord> ListMessages(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        return _store.ListMessages(sessionId);
    }

    public AiSessionRecord CreateSession(string? model = null)
    {
        var session = new AiSessionRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            Title = DefaultSessionTitle,
            Model = (model ?? string.Empty).Trim(),
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        };
        _store.SaveSession(session);
        return session;
    }

    public bool DeleteSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        return _store.DeleteSession(sessionId);
    }

    public AiMessageRecord AddUserMessage(AiSessionRecord session, string content)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        var message = new AiMessageRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            SessionId = session.Id,
            Role = AiChatRoles.User,
            Content = content.Trim(),
            CreatedAt = NextTimestamp(session.Id),
        };
        _store.AddMessage(message);
        if (string.IsNullOrWhiteSpace(session.Title) ||
            string.Equals(session.Title, DefaultSessionTitle, StringComparison.Ordinal))
            session.Title = MakeTitle(message.Content);
        _store.SaveSession(session);
        return message;
    }

    public AiMessageRecord CreateAssistantMessage(string sessionId, string content = "")
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        return new AiMessageRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            SessionId = sessionId,
            Role = AiChatRoles.Assistant,
            Content = content,
            CreatedAt = NextTimestamp(sessionId),
        };
    }

    public void SaveAssistantMessage(AiMessageRecord message, AiSessionRecord? session = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        _store.AddMessage(message);
        if (session is not null)
            _store.SaveSession(session);
    }

    public void DeleteMessage(string messageId)
    {
        ArgumentException.ThrowIfNullOrEmpty(messageId);
        _store.DeleteMessage(messageId);
    }

    public void TouchSession(AiSessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _store.SaveSession(session);
    }

    /// <summary>Builds the OpenAI message list: optional system prompt followed by stored user/assistant history.</summary>
    public List<ChatRequestMessage> BuildRequestMessages(string sessionId, string? systemPrompt, int maxMessages = 0)
    {
        var result = new List<ChatRequestMessage>();
        if (!string.IsNullOrWhiteSpace(systemPrompt))
        {
            result.Add(new ChatRequestMessage
            {
                Role = AiChatRoles.System,
                Content = systemPrompt.Trim(),
            });
        }

        IReadOnlyList<AiMessageRecord> messages = _store.ListMessages(sessionId);
        int skip = maxMessages > 0 && messages.Count > maxMessages ? messages.Count - maxMessages : 0;
        for (int i = skip; i < messages.Count; i++)
        {
            AiMessageRecord message = messages[i];
            if (string.IsNullOrWhiteSpace(message.Content)) continue;
            if (!string.Equals(message.Role, AiChatRoles.User, StringComparison.Ordinal) &&
                !string.Equals(message.Role, AiChatRoles.Assistant, StringComparison.Ordinal))
                continue;
            result.Add(new ChatRequestMessage
            {
                Role = message.Role,
                Content = message.Content,
            });
        }
        return result;
    }

    long NextTimestamp(string sessionId)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        IReadOnlyList<AiMessageRecord> existing = _store.ListMessages(sessionId);
        if (existing.Count == 0) return now;
        long last = existing[^1].CreatedAt;
        return now > last ? now : last + 1;
    }

    public static string MakeTitle(string content, int maxLength = DefaultTitleLength)
    {
        string collapsed = string.Join(
            ' ',
            (content ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (collapsed.Length == 0)
            return DefaultSessionTitle;
        if (collapsed.Length <= maxLength)
            return collapsed;
        return collapsed[..maxLength].TrimEnd() + "…";
    }
}
