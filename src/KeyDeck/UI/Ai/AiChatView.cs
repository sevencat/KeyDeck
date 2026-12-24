using System.Globalization;
using AwAUI;
using AwAUI.Controls;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Ai;
using KeyDeck.Core.Ai;
using KeyDeck.Storage.Records;
using StreamMark.AwAUI.Rendering;

namespace KeyDeck.UI.Ai;

/// <summary>AwAUI chat window body: session list, streaming Markdown messages, composer and AI settings panel.</summary>
public sealed class AiChatView : Component
{
    static readonly MarkdownStyle DarkMarkdownStyle = MarkdownStyle.Default(true);

    readonly AiChatManager _manager;
    readonly IDispatcher? _dispatcher;
    readonly State<int> _revision = new(0);
    readonly State<string?> _error = new((string?)null);
    readonly State<bool> _generating = new(false);
    readonly List<MessageEntry> _messages = [];

    List<AiSessionRecord> _sessions = [];
    AiConfigSnapshot _config = new(new AiOptions(), null);
    string? _currentSessionId;
    string? _streamingMessageId;
    string _inputText = string.Empty;
    bool _settingsOpen;
    bool _canRetry;
    bool _closed;

    string _editBaseUrl = string.Empty;
    string _editApiKey = string.Empty;
    string _editModel = string.Empty;
    string _editSystemPrompt = string.Empty;
    string _editTemperature = "0.7";
    string _editMaxTokens = "2048";

    public AiChatView(AiChatManager manager, IDispatcher? dispatcher = null)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _dispatcher = dispatcher;
        _config = _manager.LoadConfig();
        _sessions = _manager.Conversations.ListSessions().ToList();
        if (_sessions.Count > 0)
        {
            _currentSessionId = _sessions[0].Id;
            LoadMessages();
        }
        if (!_config.IsConfigured)
        {
            LoadSettingsFields(_config);
            _settingsOpen = true;
        }
    }

    public string? CurrentSessionId => _currentSessionId;

    public bool IsSettingsOpen => _settingsOpen;

    protected override string? GlobalStyleSheet => AiStyles.Css;

    protected override Node Build()
    {
        _ = _revision.Value;
        _ = _error.Value;
        _ = _generating.Value;
        return _settingsOpen ? BuildSettings() : BuildChat();
    }

    public Task SendMessageAsync(string text)
    {
        if (_closed)
            return Task.CompletedTask;
        string content = (text ?? string.Empty).Trim();
        if (content.Length == 0 || _generating.Value)
            return Task.CompletedTask;

        AiConfigSnapshot config = _manager.LoadConfig();
        if (!config.IsConfigured)
        {
            LoadSettingsFields(config);
            _error.Value = "请先在设置中填写 Base URL、模型名与 API Key。";
            _settingsOpen = true;
            _revision.Value++;
            return Task.CompletedTask;
        }
        _config = config;

        AiSessionRecord? session = _currentSessionId is null
            ? null
            : _manager.Conversations.GetSession(_currentSessionId);
        if (session is null)
        {
            session = _manager.Conversations.CreateSession(_config.Options.Model);
            _sessions = _manager.Conversations.ListSessions().ToList();
            _currentSessionId = session.Id;
            _messages.Clear();
        }

        _inputText = string.Empty;
        _error.Value = null;
        _canRetry = false;
        _generating.Value = true;
        _revision.Value++;

        string sessionId = _currentSessionId!;
        return RunSendAsync(sessionId, content);
    }

    async Task RunSendAsync(string sessionId, string content)
    {
        try
        {
            AiSendOutcome outcome = await _manager.SendAsync(
                sessionId,
                content,
                started => RunOnUi(() => OnAssistantStarted(sessionId, started)),
                delta => RunOnUi(() => OnDelta(sessionId, delta))).ConfigureAwait(false);
            RunOnUi(() => OnSendFinished(sessionId, outcome));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => OnUnexpectedError(sessionId, ex));
        }
    }

    async Task RunRetryAsync(string sessionId)
    {
        try
        {
            AiSendOutcome outcome = await _manager.RetryAsync(
                sessionId,
                started => RunOnUi(() => OnAssistantStarted(sessionId, started)),
                delta => RunOnUi(() => OnDelta(sessionId, delta))).ConfigureAwait(false);
            RunOnUi(() => OnSendFinished(sessionId, outcome));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => OnUnexpectedError(sessionId, ex));
        }
    }

    public void CancelGeneration() => _manager.Cancel();

    public void HandleWindowClosed()
    {
        _closed = true;
        _manager.Cancel();
    }

    void RunOnUi(Action action)
    {
        if (_closed)
            return;
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(() =>
            {
                if (!_closed)
                    action();
            });
            return;
        }
        action();
    }

    void OnAssistantStarted(string sessionId, AiSendStarted started)
    {
        if (_closed)
            return;

        if (sessionId == _currentSessionId)
        {
            if (started.UserMessage is not null &&
                !_messages.Exists(entry => entry.Record.Id == started.UserMessage.Id))
                _messages.Add(new MessageEntry(started.UserMessage));

            if (!_messages.Exists(entry => entry.Record.Id == started.AssistantMessage.Id))
            {
                var markdown = CreateMarkdown(string.Empty, streaming: true);
                _messages.Add(new MessageEntry(started.AssistantMessage) { Markdown = markdown });
            }
            _streamingMessageId = started.AssistantMessage.Id;
        }
        RefreshSessions();
        _revision.Value++;
    }

    void OnDelta(string sessionId, string delta)
    {
        if (_closed || sessionId != _currentSessionId || _streamingMessageId is null)
            return;
        MessageEntry? entry = _messages.Find(item => item.Record.Id == _streamingMessageId);
        entry?.Markdown?.Append(delta);
    }

    void OnSendFinished(string sessionId, AiSendOutcome outcome)
    {
        if (_closed)
            return;

        string? streamingId = _streamingMessageId;
        _streamingMessageId = null;
        _generating.Value = false;

        if (sessionId == _currentSessionId)
        {
            MessageEntry? entry = streamingId is null
                ? null
                : _messages.Find(item => item.Record.Id == streamingId);
            switch (outcome.Status)
            {
                case AiSendStatus.Completed:
                case AiSendStatus.Cancelled:
                    if (entry is not null)
                    {
                        entry.Record.Content = outcome.FullText;
                        if (entry.Markdown is not null)
                        {
                            entry.Markdown.ShowStreamCaret = false;
                            entry.Markdown.Complete();
                        }
                        if (outcome.Status == AiSendStatus.Cancelled && outcome.FullText.Length == 0)
                            _messages.Remove(entry);
                    }
                    _error.Value = null;
                    _canRetry = false;
                    break;
                case AiSendStatus.Failed:
                    if (entry is not null)
                        _messages.Remove(entry);
                    _error.Value = string.IsNullOrWhiteSpace(outcome.Error) ? "AI 请求失败。" : outcome.Error;
                    _canRetry = !string.IsNullOrEmpty(outcome.AssistantMessage.Id) &&
                        outcome.AssistantMessage.SessionId == sessionId;
                    break;
                case AiSendStatus.Disabled:
                    if (entry is not null)
                        _messages.Remove(entry);
                    _error.Value = string.IsNullOrWhiteSpace(outcome.Error) ? "AI 问答功能已关闭。" : outcome.Error;
                    _canRetry = false;
                    break;
            }
        }

        RefreshSessions();
        if (_currentSessionId is not null && !_sessions.Exists(session => session.Id == _currentSessionId))
        {
            _currentSessionId = _sessions.Count > 0 ? _sessions[0].Id : null;
            LoadMessages();
        }
        _revision.Value++;
    }

    void OnUnexpectedError(string sessionId, Exception ex)
    {
        if (_closed)
            return;
        _streamingMessageId = null;
        _generating.Value = false;
        if (sessionId == _currentSessionId)
        {
            MessageEntry? last = _messages.Count > 0 ? _messages[^1] : null;
            if (last is not null &&
                string.Equals(last.Record.Role, AiChatRoles.Assistant, StringComparison.Ordinal) &&
                last.Record.Content.Length == 0)
                _messages.Remove(last);
            _error.Value = $"AI 请求失败：{ex.Message}";
            _canRetry = true;
        }
        RefreshSessions();
        _revision.Value++;
    }

    void RefreshSessions()
    {
        _sessions = _manager.Conversations.ListSessions().ToList();
    }

    void LoadMessages()
    {
        _messages.Clear();
        if (_currentSessionId is null)
            return;
        foreach (AiMessageRecord message in _manager.Conversations.ListMessages(_currentSessionId))
        {
            var entry = new MessageEntry(message);
            if (string.Equals(message.Role, AiChatRoles.Assistant, StringComparison.Ordinal))
                entry.Markdown = CreateMarkdown(message.Content, streaming: false);
            _messages.Add(entry);
        }
    }

    static AwA.Arc.Markdown CreateMarkdown(string content, bool streaming) => new()
    {
        Class = "ai-message-markdown",
        FontSize = 14,
        StyleOverride = DarkMarkdownStyle,
        IsPaced = false,
        ShowStreamCaret = streaming,
        Text = content,
    };

    void SelectSession(string sessionId)
    {
        _currentSessionId = sessionId;
        _error.Value = null;
        _canRetry = false;
        _settingsOpen = false;
        LoadMessages();
        _revision.Value++;
    }

    void NewSession()
    {
        if (_closed || _generating.Value)
            return;
        AiConfigSnapshot config = _manager.LoadConfig();
        _config = config;
        AiSessionRecord session = _manager.Conversations.CreateSession(config.Options.Model);
        RefreshSessions();
        SelectSession(session.Id);
    }

    void DeleteCurrentSession()
    {
        if (_closed || _generating.Value || _currentSessionId is null)
            return;
        _manager.Conversations.DeleteSession(_currentSessionId);
        RefreshSessions();
        _currentSessionId = _sessions.Count > 0 ? _sessions[0].Id : null;
        _error.Value = null;
        _canRetry = false;
        _settingsOpen = false;
        LoadMessages();
        _revision.Value++;
    }

    void OnSessionClicked(string sessionId)
    {
        if (_closed || _generating.Value || string.Equals(sessionId, _currentSessionId, StringComparison.Ordinal))
            return;
        SelectSession(sessionId);
    }

    void OpenSettings()
    {
        if (_closed)
            return;
        LoadSettingsFields(_manager.LoadConfig());
        _error.Value = null;
        _settingsOpen = true;
        _revision.Value++;
    }

    void CancelSettings()
    {
        _settingsOpen = false;
        _error.Value = null;
        _canRetry = false;
        _revision.Value++;
    }

    void LoadSettingsFields(AiConfigSnapshot config)
    {
        _editBaseUrl = config.Options.BaseUrl ?? string.Empty;
        _editApiKey = config.ApiKey ?? string.Empty;
        _editModel = config.Options.Model ?? string.Empty;
        _editSystemPrompt = config.Options.SystemPrompt ?? string.Empty;
        _editTemperature = config.Options.Temperature.ToString("0.##", CultureInfo.InvariantCulture);
        _editMaxTokens = config.Options.MaxTokens.ToString(CultureInfo.InvariantCulture);
    }

    void SaveSettings()
    {
        if (_closed)
            return;

        string temperatureText = (_editTemperature ?? string.Empty).Trim();
        bool parsed = double.TryParse(temperatureText, NumberStyles.Float, CultureInfo.InvariantCulture, out double temperature) ||
            double.TryParse(temperatureText, NumberStyles.Float, CultureInfo.CurrentCulture, out temperature);
        if (!parsed || double.IsNaN(temperature) || double.IsInfinity(temperature) ||
            temperature < AiOptions.MinTemperature || temperature > AiOptions.MaxTemperature)
        {
            _error.Value = "温度必须是 0 到 2 之间的数字。";
            _revision.Value++;
            return;
        }

        string tokensText = (_editMaxTokens ?? string.Empty).Trim();
        if (!int.TryParse(tokensText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxTokens) ||
            maxTokens <= 0 || maxTokens > AiOptions.MaxAllowedTokens)
        {
            _error.Value = $"Max Tokens 必须是 1 到 {AiOptions.MaxAllowedTokens} 之间的整数。";
            _revision.Value++;
            return;
        }

        var options = new AiOptions
        {
            BaseUrl = (_editBaseUrl ?? string.Empty).Trim(),
            Model = (_editModel ?? string.Empty).Trim(),
            SystemPrompt = (_editSystemPrompt ?? string.Empty).Trim(),
            Temperature = temperature,
            MaxTokens = maxTokens,
        };
        try
        {
            _manager.SaveConfig(options, _editApiKey);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _error.Value = $"保存设置失败：{ex.Message}";
            _revision.Value++;
            return;
        }

        _config = _manager.LoadConfig();
        _error.Value = null;
        _canRetry = false;
        _settingsOpen = false;
        _revision.Value++;
    }

    void Retry()
    {
        if (_closed || _generating.Value || _currentSessionId is null)
            return;
        AiConfigSnapshot config = _manager.LoadConfig();
        if (!config.IsConfigured)
        {
            OpenSettings();
            return;
        }
        _config = config;
        _error.Value = null;
        _canRetry = false;
        _generating.Value = true;
        _revision.Value++;
        string sessionId = _currentSessionId;
        _ = RunRetryAsync(sessionId);
    }

    void ClearError()
    {
        _error.Value = null;
        _canRetry = false;
        _revision.Value++;
    }

    void StartSendFromInput()
    {
        string text = (_inputText ?? string.Empty).Trim();
        if (text.Length == 0 || _generating.Value)
            return;
        _ = SendMessageAsync(text);
    }

    Node BuildChat()
    {
        return new Div
        {
            Class = "ai-root",
            Children = [BuildSidebar(), BuildMain()],
        };
    }

    Node BuildSidebar()
    {
        var items = new Div { Class = "ai-session-list" };
        if (_sessions.Count == 0)
        {
            items.Children.Add(new Text("暂无会话") { Class = "ai-session-empty" });
        }
        else
        {
            foreach (AiSessionRecord session in _sessions)
            {
                string id = session.Id;
                bool selected = string.Equals(id, _currentSessionId, StringComparison.Ordinal);
                string title = string.IsNullOrWhiteSpace(session.Title)
                    ? AiConversationService.DefaultSessionTitle
                    : session.Title;
                items.Children.Add(new Div
                {
                    Class = selected ? "ai-session-item is-selected" : "ai-session-item",
                    OnClick = _ => OnSessionClicked(id),
                    Children = [new Text(title) { Class = "ai-session-title" }],
                });
            }
        }

        return new Div
        {
            Class = "ai-sidebar",
            Children = new NodeList
            {
                new Div
                {
                    Class = "ai-sidebar-head",
                    Children =
                    [
                        new Text("会话") { Class = "ai-sidebar-heading" },
                        BuildButton("＋ 新建", "ai-btn ai-btn-small", NewSession, enabled: !_generating.Value),
                    ],
                },
                new ScrollViewer
                {
                    Class = "ai-session-scroll",
                    VerticalScroll = true,
                    HorizontalScroll = false,
                    Content = items,
                },
                new Div
                {
                    Class = "ai-sidebar-foot",
                    Children =
                    [
                        BuildButton("删除", "ai-btn ai-btn-small is-danger", DeleteCurrentSession, enabled: _currentSessionId is not null && !_generating.Value),
                        BuildButton("设置", "ai-btn ai-btn-small", OpenSettings),
                    ],
                },
            },
        };
    }

    Node BuildMain()
    {
        AiSessionRecord? current = _currentSessionId is null
            ? null
            : _sessions.Find(session => session.Id == _currentSessionId);
        string title = current is { Title.Length: > 0 } ? current.Title : "AI 问答";
        string model = string.IsNullOrWhiteSpace(_config.Options.Model) ? "未配置模型" : _config.Options.Model;
        string meta = _generating.Value
            ? "生成中…"
            : _config.IsConfigured ? $"模型：{model}" : "尚未配置，请打开设置";

        var main = new Div { Class = "ai-main" };
        main.Children.Add(new Div
        {
            Class = "ai-header",
            Children =
            [
                new Text(title) { Class = "ai-header-title" },
                new Text(meta) { Class = "ai-header-meta" },
            ],
        });
        main.Children.Add(BuildMessagesArea());
        if (!string.IsNullOrEmpty(_error.Value))
            main.Children.Add(BuildErrorBar(_error.Value!));
        main.Children.Add(BuildComposer());
        return main;
    }

    Node BuildMessagesArea()
    {
        var list = new Div { Class = "ai-messages" };
        if (_messages.Count == 0)
        {
            list.Children.Add(new Div
            {
                Class = "ai-empty",
                Children =
                [
                    new Text("开始新的对话") { Class = "ai-empty-title" },
                    new Text(_config.IsConfigured
                        ? "在下方输入问题，回复会以 Markdown 流式显示。"
                        : "首次使用请先在设置中填写 Base URL、模型名与 API Key。")
                    {
                        Class = "ai-empty-hint",
                    },
                ],
            });
        }
        else
        {
            foreach (MessageEntry entry in _messages)
            {
                bool isUser = string.Equals(entry.Record.Role, AiChatRoles.User, StringComparison.Ordinal);
                var bubble = new Div { Class = isUser ? "ai-message is-user" : "ai-message is-assistant" };
                bubble.Children.Add(new Text(isUser ? "你" : "AI") { Class = "ai-message-role" });
                if (isUser)
                    bubble.Children.Add(new AwAUI.UI.SelectableTextBlock(entry.Record.Content) { Class = "ai-message-text" });
                else if (entry.Markdown is not null)
                    bubble.Children.Add(entry.Markdown);
                list.Children.Add(bubble);
            }
        }

        return new ScrollViewer
        {
            Class = "ai-messages-scroll",
            VerticalScroll = true,
            HorizontalScroll = false,
            Content = list,
        };
    }

    Node BuildErrorBar(string message)
    {
        var children = new NodeList
        {
            new Text(message) { Class = "ai-error-text" },
        };
        if (_canRetry && !_generating.Value)
            children.Add(BuildButton("重试", "ai-btn ai-btn-small", Retry));
        children.Add(new Div
        {
            Class = "ai-error-close",
            OnClick = _ => ClearError(),
            Children = [new Text("×") { Class = "ai-error-close-text" }],
        });
        return new Div { Class = "ai-error", Children = children };
    }

    Node BuildComposer()
    {
        bool generating = _generating.Value;
        var input = new TextBox
        {
            Class = "ai-input",
            Text = _inputText,
            AcceptsReturn = true,
            Watermark = "输入消息…（Enter 发送，Shift+Enter 换行）",
            TextChanged = value => _inputText = value ?? string.Empty,
        };
        return new Div
        {
            Class = "ai-composer",
            Children =
            [
                new Div
                {
                    Class = "ai-input-wrap",
                    OnKeyDown = OnComposerKeyDown,
                    Children = [input],
                },
                BuildButton(
                    generating ? "停止" : "发送",
                    generating ? "ai-btn is-stop" : "ai-btn is-primary",
                    () =>
                    {
                        if (_generating.Value)
                            CancelGeneration();
                        else
                            StartSendFromInput();
                    }),
            ],
        };
    }

    void OnComposerKeyDown(KeyEvent e)
    {
        if (e.Key is not ("Enter" or "NumpadEnter"))
            return;
        if (e.IsComposing)
            return;
        if ((e.Modifiers & KeyModifiers.Shift) != 0)
            return;
        e.PreventDefault();
        e.StopPropagation();
        StartSendFromInput();
    }

    Node BuildSettings()
    {
        var body = new Div { Class = "ai-settings-body" };
        body.Children.Add(new Text("AI 设置") { Class = "ai-settings-title" });
        body.Children.Add(new Text("配置 OpenAI 兼容接口。API Key 经 Windows DPAPI 加密保存在本机，不写入日志。")
        {
            Class = "ai-settings-hint",
        });
        if (!string.IsNullOrEmpty(_error.Value))
            body.Children.Add(BuildErrorBar(_error.Value!));

        body.Children.Add(BuildField("Base URL", new TextBox
        {
            Class = "ai-field-input",
            Text = _editBaseUrl,
            Watermark = "https://api.openai.com/v1",
            TextChanged = value => _editBaseUrl = value ?? string.Empty,
        }));
        body.Children.Add(BuildField("API Key", new TextBox
        {
            Class = "ai-field-input",
            Text = _editApiKey,
            IsPassword = true,
            Watermark = "sk-...",
            TextChanged = value => _editApiKey = value ?? string.Empty,
        }));
        body.Children.Add(BuildField("模型名", new TextBox
        {
            Class = "ai-field-input",
            Text = _editModel,
            Watermark = "gpt-4o-mini",
            TextChanged = value => _editModel = value ?? string.Empty,
        }));
        body.Children.Add(BuildField("系统提示词", new TextBox
        {
            Class = "ai-field-input is-multiline",
            Text = _editSystemPrompt,
            AcceptsReturn = true,
            Watermark = "可选，用于设定助手角色与风格",
            TextChanged = value => _editSystemPrompt = value ?? string.Empty,
        }));

        body.Children.Add(new Div
        {
            Class = "ai-settings-row",
            Children =
            [
                BuildField("温度 (0–2)", new TextBox
                {
                    Class = "ai-field-input",
                    Text = _editTemperature,
                    Watermark = "0.7",
                    TextChanged = value => _editTemperature = value ?? string.Empty,
                }),
                BuildField("Max Tokens", new TextBox
                {
                    Class = "ai-field-input",
                    Text = _editMaxTokens,
                    Watermark = "2048",
                    TextChanged = value => _editMaxTokens = value ?? string.Empty,
                }),
            ],
        });

        body.Children.Add(new Div
        {
            Class = "ai-settings-actions",
            Children =
            [
                BuildButton("取消", "ai-btn", CancelSettings),
                BuildButton("保存", "ai-btn is-primary", SaveSettings),
            ],
        });

        return new Div
        {
            Class = "ai-settings-root",
            Children =
            [
                new ScrollViewer
                {
                    Class = "ai-settings-scroll",
                    VerticalScroll = true,
                    HorizontalScroll = false,
                    Content = body,
                },
            ],
        };
    }

    static Node BuildField(string label, Node input)
    {
        return new Div
        {
            Class = "ai-field",
            Children =
            [
                new Text(label) { Class = "ai-field-label" },
                input,
            ],
        };
    }

    static AwAUI.Controls.Button BuildButton(string label, string cssClass, Action onClick, bool enabled = true)
    {
        return new AwAUI.Controls.Button
        {
            Class = cssClass,
            IsEnabled = enabled,
            OnClick = _ => onClick(),
            Children = [new Text(label) { Class = "ai-btn-text" }],
        };
    }

    sealed class MessageEntry
    {
        public MessageEntry(AiMessageRecord record) => Record = record;

        public AiMessageRecord Record { get; }

        public AwA.Arc.Markdown? Markdown { get; set; }
    }
}
