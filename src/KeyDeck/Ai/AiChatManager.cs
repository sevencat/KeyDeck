using System.Diagnostics;
using System.Text;
using KeyDeck.Core.Ai;
using KeyDeck.Core.Features;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;

namespace KeyDeck.Ai;

public enum AiSendStatus
{
    Completed,
    Cancelled,
    Failed,
    Disabled,
}

public sealed record AiSendStarted(
    AiSessionRecord Session,
    AiMessageRecord? UserMessage,
    AiMessageRecord AssistantMessage);

public sealed record AiSendOutcome(
    AiSendStatus Status,
    AiMessageRecord AssistantMessage,
    string FullText,
    string? Error);

/// <summary>
/// Orchestrates one AI chat request: persists the user message, streams the assistant reply,
/// tracks cancellation, and reacts to the ai feature-group switch turning off.
/// </summary>
public sealed class AiChatManager : IDisposable
{
    readonly FeatureRegistry? _features;
    readonly AiSettingsService _settings;
    readonly OpenAiChatClient _client;
    readonly object _gate = new();
    CancellationTokenSource? _activeCts;
    bool _disposed;

    public AiChatManager(
        FeatureRegistry? features,
        AiConversationStore store,
        AiSettingsService settings,
        OpenAiChatClient client)
    {
        ArgumentNullException.ThrowIfNull(store);
        Conversations = new AiConversationService(store);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _features = features;
        if (_features is not null)
            _features.GroupEnabledChanged += OnGroupEnabledChanged;
    }

    public AiConversationService Conversations { get; }

    /// <summary>Raised after the ai feature group is turned off (the active request was already cancelled).</summary>
    public event Action? GroupDisabled;

    public bool IsGenerating
    {
        get
        {
            lock (_gate)
                return _activeCts is not null;
        }
    }

    public AiConfigSnapshot LoadConfig() => _settings.Load();

    public void SaveConfig(AiOptions options, string? apiKey) => _settings.Save(options, apiKey);

    public Task<AiSendOutcome> SendAsync(
        string sessionId,
        string userText,
        Action<AiSendStarted>? onStarted = null,
        Action<string>? onDelta = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userText);
        return SendCoreAsync(sessionId, userText.Trim(), addUserMessage: true, onStarted, onDelta);
    }

    public Task<AiSendOutcome> RetryAsync(
        string sessionId,
        Action<AiSendStarted>? onStarted = null,
        Action<string>? onDelta = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        return SendCoreAsync(sessionId, null, addUserMessage: false, onStarted, onDelta);
    }

    public void Cancel()
    {
        CancellationTokenSource? cts;
        lock (_gate)
            cts = _activeCts;
        if (cts is null) return;
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    async Task<AiSendOutcome> SendCoreAsync(
        string sessionId,
        string? userText,
        bool addUserMessage,
        Action<AiSendStarted>? onStarted,
        Action<string>? onDelta)
    {
        if (_features is not null && !_features.IsGroupEnabled(KeyDeckFeatures.AiGroupId))
            return new AiSendOutcome(AiSendStatus.Disabled, new AiMessageRecord(), string.Empty, "AI 问答功能已关闭。");

        AiConfigSnapshot config = _settings.Load();
        if (!config.IsConfigured)
            return new AiSendOutcome(AiSendStatus.Failed, new AiMessageRecord(), string.Empty, "请先在设置中填写 Base URL、模型名与 API Key。");

        AiSessionRecord? session = Conversations.GetSession(sessionId);
        if (session is null)
            return new AiSendOutcome(AiSendStatus.Failed, new AiMessageRecord(), string.Empty, "会话不存在。");

        using var cts = new CancellationTokenSource();
        lock (_gate)
        {
            _activeCts?.Cancel();
            _activeCts = cts;
        }

        AiMessageRecord? userMessage = null;
        if (addUserMessage)
        {
            userMessage = Conversations.AddUserMessage(session, userText!);
            if (!string.Equals(session.Model, config.Options.Model, StringComparison.Ordinal))
            {
                session.Model = config.Options.Model;
                Conversations.TouchSession(session);
            }
        }

        AiMessageRecord assistant = Conversations.CreateAssistantMessage(session.Id);
        List<ChatRequestMessage> history = Conversations.BuildRequestMessages(session.Id, config.Options.SystemPrompt);
        if (!history.Exists(message => string.Equals(message.Role, AiChatRoles.User, StringComparison.Ordinal)))
        {
            ClearActive(cts);
            return new AiSendOutcome(AiSendStatus.Failed, assistant, string.Empty, "没有可重试的消息。");
        }

        onStarted?.Invoke(new AiSendStarted(session, userMessage, assistant));

        var request = new AiChatRequest
        {
            BaseUrl = config.Options.BaseUrl,
            ApiKey = config.ApiKey!,
            Model = config.Options.Model,
            Temperature = config.Options.Temperature,
            MaxTokens = config.Options.MaxTokens,
            Messages = history,
        };

        var builder = new StringBuilder();
        try
        {
            AiChatResponse response = await _client.StreamChatAsync(
                request,
                delta =>
                {
                    builder.Append(delta);
                    onDelta?.Invoke(delta);
                },
                cts.Token).ConfigureAwait(false);

            assistant.Content = string.IsNullOrEmpty(response.Text) ? builder.ToString() : response.Text;
            if (assistant.Content.Length > 0)
                Conversations.SaveAssistantMessage(assistant, session);
            else
                Conversations.TouchSession(session);
            return new AiSendOutcome(AiSendStatus.Completed, assistant, assistant.Content, null);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            assistant.Content = builder.ToString();
            if (assistant.Content.Length > 0)
                TryPersistAssistant(assistant, session);
            return new AiSendOutcome(AiSendStatus.Cancelled, assistant, assistant.Content, null);
        }
        catch (AiChatException ex)
        {
            return new AiSendOutcome(AiSendStatus.Failed, assistant, builder.ToString(), ex.Message);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new AiSendOutcome(AiSendStatus.Failed, assistant, builder.ToString(), $"AI 请求失败：{ex.Message}");
        }
        finally
        {
            ClearActive(cts);
        }
    }

    void ClearActive(CancellationTokenSource cts)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_activeCts, cts))
                _activeCts = null;
        }
    }

    void TryPersistAssistant(AiMessageRecord message, AiSessionRecord session)
    {
        try
        {
            Conversations.SaveAssistantMessage(message, session);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning($"KeyDeck AI: failed to persist partial reply: {ex.Message}");
        }
    }

    void OnGroupEnabledChanged(FunctionGroup group, bool enabled)
    {
        if (enabled || !string.Equals(group.Id, KeyDeckFeatures.AiGroupId, StringComparison.Ordinal))
            return;

        Cancel();
        try
        {
            GroupDisabled?.Invoke();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning($"KeyDeck AI: group-disabled handler failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }

        if (_features is not null)
            _features.GroupEnabledChanged -= OnGroupEnabledChanged;
        Cancel();
    }
}
