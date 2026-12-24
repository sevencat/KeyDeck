using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using KeyDeck.Ai;
using KeyDeck.Core.Ai;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class AiChatTests : IDisposable
{
    readonly string _databaseDirectory =
        Path.Combine(Path.GetTempPath(), "KeyDeckAiTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_databaseDirectory))
                Directory.Delete(_databaseDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    static AiSettingsService CreateSettings(KeyDeckDatabase database, string baseUrl, string? apiKey = "sk-test-key")
    {
        var settings = new AiSettingsService(database.AppSettings, database.Secrets);
        settings.Save(new AiOptions
        {
            BaseUrl = baseUrl,
            Model = "test-model",
            SystemPrompt = "你是测试助手",
            Temperature = 0.2,
            MaxTokens = 256,
        }, apiKey);
        return settings;
    }

    [Fact]
    public void SettingsService_PersistsOptionsInAppSettingsAndEncryptsApiKey()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        var service = new AiSettingsService(database.AppSettings, database.Secrets);

        AiConfigSnapshot initial = service.Load();
        Assert.False(initial.IsConfigured);
        Assert.Equal(AiOptions.DefaultMaxTokens, initial.Options.MaxTokens);
        Assert.Null(initial.ApiKey);

        service.Save(new AiOptions
        {
            BaseUrl = "  https://example.test/v1/  ",
            Model = "  test-model ",
            SystemPrompt = " 你是测试助手 ",
            Temperature = 5,
            MaxTokens = 0,
        }, "  sk-secret-123  ");

        AiConfigSnapshot loaded = service.Load();
        Assert.True(loaded.IsConfigured);
        Assert.Equal("https://example.test/v1/", loaded.Options.BaseUrl);
        Assert.Equal("test-model", loaded.Options.Model);
        Assert.Equal("你是测试助手", loaded.Options.SystemPrompt);
        Assert.Equal(AiOptions.MaxTemperature, loaded.Options.Temperature);
        Assert.Equal(AiOptions.DefaultMaxTokens, loaded.Options.MaxTokens);
        Assert.Equal("sk-secret-123", loaded.ApiKey);

        string? json = database.AppSettings.Get(AiStorageKeys.OptionsId);
        Assert.NotNull(json);
        Assert.DoesNotContain("sk-secret-123", json);
        Assert.Contains("test-model", json);
        Assert.Equal(AiStorageKeys.ApiKeyName, Assert.Single(database.Secrets.ListNames("ai", "default")));
        Assert.True(database.Secrets.Exists(AiStorageKeys.SecretOwnerType, AiStorageKeys.SecretOwnerId, AiStorageKeys.ApiKeyName));

        service.Save(loaded.Options, "   ");
        Assert.Null(service.LoadApiKey());
        Assert.False(service.Load().IsConfigured);
        Assert.Empty(database.Secrets.ListNames("ai", "default"));
    }

    [Fact]
    public void ConversationService_PersistsSessionsMessagesAndBuildsHistory()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        var service = new AiConversationService(database.Ai);
        AiSessionRecord session = service.CreateSession("gpt-test");
        Assert.Equal(AiConversationService.DefaultSessionTitle, session.Title);

        string longText = "请帮我解释一下 C# 委托、事件与 LINQ 的核心区别以及适用场景，并给出简短示例。\n第二行";
        AiMessageRecord user = service.AddUserMessage(session, longText);
        Assert.Equal(AiConversationService.DefaultTitleLength + 1, session.Title.Length);
        Assert.EndsWith("…", session.Title);
        Assert.Equal(AiChatRoles.User, user.Role);

        AiMessageRecord assistant = service.CreateAssistantMessage(session.Id);
        Assert.True(assistant.CreatedAt > user.CreatedAt);
        assistant.Content = "**委托**是方法引用。";
        service.SaveAssistantMessage(assistant, session);

        IReadOnlyList<AiMessageRecord> messages = service.ListMessages(session.Id);
        Assert.Equal(2, messages.Count);
        Assert.Equal(AiChatRoles.User, messages[0].Role);
        Assert.Equal(AiChatRoles.Assistant, messages[1].Role);
        Assert.Equal("**委托**是方法引用。", messages[1].Content);

        List<ChatRequestMessage> history = service.BuildRequestMessages(session.Id, "系统提示");
        Assert.Equal(3, history.Count);
        Assert.Equal("system", history[0].Role);
        Assert.Equal("系统提示", history[0].Content);
        Assert.Equal(longText.Trim(), history[1].Content);
        Assert.Equal("**委托**是方法引用。", history[2].Content);

        Assert.True(service.DeleteSession(session.Id));
        Assert.Null(service.GetSession(session.Id));
        Assert.Empty(service.ListMessages(session.Id));
        Assert.Equal("短标题", AiConversationService.MakeTitle("  短标题  "));
        Assert.Equal(AiConversationService.DefaultSessionTitle, AiConversationService.MakeTitle("   "));
    }

    [Fact]
    public void Client_BuildsChatCompletionsEndpoint()
    {
        Assert.Equal(
            "https://api.example.com/v1/chat/completions",
            OpenAiChatClient.BuildEndpointUri("https://api.example.com/v1").ToString());
        Assert.Equal(
            "https://api.example.com/v1/chat/completions",
            OpenAiChatClient.BuildEndpointUri("https://api.example.com/v1/").ToString());
        Assert.Equal(
            "https://api.example.com/v1/chat/completions",
            OpenAiChatClient.BuildEndpointUri("https://api.example.com/v1/chat/completions").ToString());
        Assert.Equal(
            "http://127.0.0.1:8080/chat/completions",
            OpenAiChatClient.BuildEndpointUri(" http://127.0.0.1:8080 ").ToString());
        Assert.Throws<AiChatException>(() => OpenAiChatClient.BuildEndpointUri(""));
        Assert.Throws<AiChatException>(() => OpenAiChatClient.BuildEndpointUri("ftp://example.com"));
    }

    [Fact]
    public async Task Client_StreamsSseDeltasFromLocalFakeServer()
    {
        RecordedRequest? captured = null;
        using var server = new FakeSseServer(async (request, stream, ct) =>
        {
            captured = request;
            await SendSseHeadersAsync(stream, ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"role":"assistant","content":"你好"}}]}""", ct);
            await Task.Delay(60, ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"content":"，**世界**"}}]}""", ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{},"finish_reason":"stop"}]}""", ct);
            await SendSseDataAsync(stream, "[DONE]", ct);
        });

        using var client = new OpenAiChatClient();
        var deltas = new List<string>();
        AiChatResponse response = await client.StreamChatAsync(
            new AiChatRequest
            {
                BaseUrl = server.BaseUrl,
                ApiKey = "sk-test-key",
                Model = "test-model",
                Temperature = 0.3,
                MaxTokens = 128,
                Messages =
                [
                    new ChatRequestMessage { Role = "system", Content = "系统" },
                    new ChatRequestMessage { Role = "user", Content = "你好" },
                ],
            },
            delta => deltas.Add(delta)).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("你好，**世界**", response.Text);
        Assert.Equal("stop", response.FinishReason);
        Assert.Equal(["你好", "，**世界**"], deltas);
        Assert.NotNull(captured);
        Assert.Equal("POST", captured!.Method);
        Assert.Equal("/v1/chat/completions", captured.Path);
        Assert.Equal("Bearer sk-test-key", captured.Headers["Authorization"]);
        Assert.Contains("text/event-stream", captured.Headers["Accept"]);

        using JsonDocument document = JsonDocument.Parse(captured.Body);
        JsonElement root = document.RootElement;
        Assert.Equal("test-model", root.GetProperty("model").GetString());
        Assert.True(root.GetProperty("stream").GetBoolean());
        Assert.Equal(128, root.GetProperty("max_tokens").GetInt32());
        Assert.Equal(0.3, root.GetProperty("temperature").GetDouble(), 6);
        Assert.Equal(2, root.GetProperty("messages").GetArrayLength());
        Assert.Equal("system", root.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("你好", root.GetProperty("messages")[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task Client_ReportsHttpErrorWithoutLeakingApiKey()
    {
        using var server = new FakeSseServer(async (_, stream, ct) =>
            await SendJsonAsync(
                stream,
                401,
                "Unauthorized",
                """{"error":{"message":"Invalid API key sk-secret-key"}}""",
                ct));

        using var client = new OpenAiChatClient();
        AiChatException error = await Assert.ThrowsAsync<AiChatException>(() => client.StreamChatAsync(
            new AiChatRequest
            {
                BaseUrl = server.BaseUrl,
                ApiKey = "sk-secret-key",
                Model = "test-model",
                Messages = [new ChatRequestMessage { Role = "user", Content = "hi" }],
            }, cancellationToken: CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Contains("HTTP 401", error.Message);
        Assert.Contains("Invalid API key", error.Message);
        Assert.DoesNotContain("sk-secret-key", error.Message);
    }

    [Fact]
    public async Task Manager_StreamsReplyPersistsMessagesAndUpdatesSession()
    {
        using var server = new FakeSseServer(async (_, stream, ct) =>
        {
            await SendSseHeadersAsync(stream, ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"content":"这是 "}}]}""", ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"content":"**流式**回复"}}]}""", ct);
            await SendSseDataAsync(stream, "[DONE]", ct);
        });

        using var database = new KeyDeckDatabase(_databaseDirectory);
        AiSettingsService settings = CreateSettings(database, server.BaseUrl);
        using var client = new OpenAiChatClient();
        using var manager = new AiChatManager(null, database.Ai, settings, client);
        AiSessionRecord session = manager.Conversations.CreateSession("old-model");

        AiSendStarted? started = null;
        var deltas = new List<string>();
        AiSendOutcome outcome = await manager.SendAsync(
            session.Id,
            "请介绍 KeyDeck 的功能",
            value => started = value,
            delta => deltas.Add(delta)).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(AiSendStatus.Completed, outcome.Status);
        Assert.Equal("这是 **流式**回复", outcome.FullText);
        Assert.Equal(["这是 ", "**流式**回复"], deltas);
        Assert.NotNull(started);
        Assert.NotNull(started!.UserMessage);
        Assert.Equal("请介绍 KeyDeck 的功能", started.UserMessage!.Content);
        Assert.Equal(AiChatRoles.Assistant, started.AssistantMessage.Role);
        Assert.Equal(session.Id, started.AssistantMessage.SessionId);

        IReadOnlyList<AiMessageRecord> messages = manager.Conversations.ListMessages(session.Id);
        Assert.Equal(2, messages.Count);
        Assert.Equal(AiChatRoles.User, messages[0].Role);
        Assert.Equal("请介绍 KeyDeck 的功能", messages[0].Content);
        Assert.Equal(AiChatRoles.Assistant, messages[1].Role);
        Assert.Equal("这是 **流式**回复", messages[1].Content);

        AiSessionRecord? saved = manager.Conversations.GetSession(session.Id);
        Assert.NotNull(saved);
        Assert.Equal("请介绍 KeyDeck 的功能", saved!.Title);
        Assert.Equal("test-model", saved.Model);
        Assert.False(manager.IsGenerating);
    }

    [Fact]
    public async Task Manager_ReportsFailureAndRetriesWithoutDuplicatingUserMessage()
    {
        var bodies = new List<string>();
        int requestCount = 0;
        using var server = new FakeSseServer(async (request, stream, ct) =>
        {
            lock (bodies)
                bodies.Add(request.Body);
            if (Interlocked.Increment(ref requestCount) == 1)
            {
                await SendJsonAsync(stream, 500, "Internal Server Error", """{"error":{"message":"boom"}}""", ct);
                return;
            }

            await SendSseHeadersAsync(stream, ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"content":"重试成功"}}]}""", ct);
            await SendSseDataAsync(stream, "[DONE]", ct);
        });

        using var database = new KeyDeckDatabase(_databaseDirectory);
        AiSettingsService settings = CreateSettings(database, server.BaseUrl);
        using var client = new OpenAiChatClient();
        using var manager = new AiChatManager(null, database.Ai, settings, client);
        AiSessionRecord session = manager.Conversations.CreateSession();

        AiSendOutcome failed = await manager.SendAsync(session.Id, "第一次问题")
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(AiSendStatus.Failed, failed.Status);
        Assert.Contains("HTTP 500", failed.Error);
        Assert.Contains("boom", failed.Error);
        Assert.Single(manager.Conversations.ListMessages(session.Id));

        AiSendStarted? retryStarted = null;
        var deltas = new List<string>();
        AiSendOutcome retried = await manager.RetryAsync(
            session.Id,
            value => retryStarted = value,
            delta => deltas.Add(delta)).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(AiSendStatus.Completed, retried.Status);
        Assert.Equal("重试成功", retried.FullText);
        Assert.Equal(["重试成功"], deltas);
        Assert.NotNull(retryStarted);
        Assert.Null(retryStarted!.UserMessage);

        IReadOnlyList<AiMessageRecord> messages = manager.Conversations.ListMessages(session.Id);
        Assert.Equal(2, messages.Count);
        Assert.Equal("第一次问题", messages[0].Content);
        Assert.Equal("重试成功", messages[1].Content);

        lock (bodies)
        {
            Assert.Equal(2, bodies.Count);
            using JsonDocument retryBody = JsonDocument.Parse(bodies[1]);
            JsonElement requestMessages = retryBody.RootElement.GetProperty("messages");
            Assert.Equal(2, requestMessages.GetArrayLength());
            Assert.Equal("system", requestMessages[0].GetProperty("role").GetString());
            Assert.Equal("user", requestMessages[1].GetProperty("role").GetString());
            Assert.Equal("第一次问题", requestMessages[1].GetProperty("content").GetString());
        }
    }

    [Fact]
    public async Task Manager_DisablingAiGroupCancelsRequestAndKeepsConversationData()
    {
        using var server = new FakeSseServer(async (_, stream, ct) =>
        {
            await SendSseHeadersAsync(stream, ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"content":"部分回复"}}]}""", ct);
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
        });

        using var database = new KeyDeckDatabase(_databaseDirectory);
        AiSettingsService settings = CreateSettings(database, server.BaseUrl);
        using var client = new OpenAiChatClient();
        FeatureRegistry registry = KeyDeckFeatures.CreateRegistry();
        using var manager = new AiChatManager(registry, database.Ai, settings, client);
        bool groupDisabled = false;
        manager.GroupDisabled += () => groupDisabled = true;
        AiSessionRecord session = manager.Conversations.CreateSession();

        var firstDelta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<AiSendOutcome> sendTask = manager.SendAsync(
            session.Id,
            "测试取消",
            null,
            _ => firstDelta.TrySetResult());
        await firstDelta.Task.WaitAsync(TimeSpan.FromSeconds(10));

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, false);
        Assert.True(groupDisabled);
        Assert.DoesNotContain(registry.GetEnabledSearchFeatures(), feature => feature.Id == KeyDeckFeatures.AiFeatureId);
        Assert.Empty(UnifiedSearch.Search([], registry.GetEnabledSearchFeatures(), "AI 问答", registry.GetGroupName));
        Assert.False(await registry.ActivateAsync(KeyDeckFeatures.AiFeatureId));

        AiSendOutcome outcome = await sendTask.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(AiSendStatus.Cancelled, outcome.Status);
        Assert.Equal("部分回复", outcome.FullText);
        Assert.False(manager.IsGenerating);

        IReadOnlyList<AiMessageRecord> messages = manager.Conversations.ListMessages(session.Id);
        Assert.Equal(2, messages.Count);
        Assert.Equal("测试取消", messages[0].Content);
        Assert.Equal("部分回复", messages[1].Content);
        Assert.NotNull(manager.Conversations.GetSession(session.Id));

        registry.SetGroupEnabled(KeyDeckFeatures.AiGroupId, true);
        Assert.Contains(registry.GetEnabledSearchFeatures(), feature => feature.Id == KeyDeckFeatures.AiFeatureId);
    }

    [Fact]
    public async Task Manager_CancelStopsStreamingAndPersistsPartialReply()
    {
        using var server = new FakeSseServer(async (_, stream, ct) =>
        {
            await SendSseHeadersAsync(stream, ct);
            await SendSseDataAsync(stream, """{"choices":[{"delta":{"content":"用户停止了"}}]}""", ct);
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
        });

        using var database = new KeyDeckDatabase(_databaseDirectory);
        AiSettingsService settings = CreateSettings(database, server.BaseUrl);
        using var client = new OpenAiChatClient();
        using var manager = new AiChatManager(null, database.Ai, settings, client);
        AiSessionRecord session = manager.Conversations.CreateSession();

        var firstDelta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<AiSendOutcome> sendTask = manager.SendAsync(
            session.Id,
            "停止测试",
            null,
            _ => firstDelta.TrySetResult());
        await firstDelta.Task.WaitAsync(TimeSpan.FromSeconds(10));

        manager.Cancel();
        AiSendOutcome outcome = await sendTask.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(AiSendStatus.Cancelled, outcome.Status);
        Assert.Equal("用户停止了", outcome.FullText);

        IReadOnlyList<AiMessageRecord> messages = manager.Conversations.ListMessages(session.Id);
        Assert.Equal(2, messages.Count);
        Assert.Equal("用户停止了", messages[1].Content);
    }

    static Task SendSseHeadersAsync(NetworkStream stream, CancellationToken ct) =>
        WriteTextAsync(
            stream,
            "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream; charset=utf-8\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n",
            ct);

    static Task SendSseDataAsync(NetworkStream stream, string data, CancellationToken ct) =>
        WriteTextAsync(stream, $"data: {data}\n\n", ct);

    static async Task SendJsonAsync(NetworkStream stream, int status, string reason, string json, CancellationToken ct)
    {
        byte[] body = Encoding.UTF8.GetBytes(json);
        string headers = $"HTTP/1.1 {status} {reason}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(headers).AsMemory(), ct).ConfigureAwait(false);
        await stream.WriteAsync(body.AsMemory(), ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    static async Task WriteTextAsync(NetworkStream stream, string text, CancellationToken ct)
    {
        await stream.WriteAsync(Encoding.UTF8.GetBytes(text).AsMemory(), ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    sealed record RecordedRequest(string Method, string Path, IReadOnlyDictionary<string, string> Headers, string Body);

    sealed class FakeSseServer : IDisposable
    {
        readonly TcpListener _listener;
        readonly CancellationTokenSource _cts = new();
        readonly Task _acceptLoop;
        readonly Func<RecordedRequest, NetworkStream, CancellationToken, Task> _handler;

        public FakeSseServer(Func<RecordedRequest, NetworkStream, CancellationToken, Task> handler)
        {
            _handler = handler;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        public int Port { get; }

        public string BaseUrl => $"http://127.0.0.1:{Port}/v1";

        async Task AcceptLoopAsync()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
                    _ = Task.Run(() => HandleClientAsync(client));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (SocketException)
            {
            }
        }

        async Task HandleClientAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    NetworkStream stream = client.GetStream();
                    RecordedRequest? request = await ReadRequestAsync(stream, _cts.Token).ConfigureAwait(false);
                    if (request is null)
                        return;
                    await _handler(request, stream, _cts.Token).ConfigureAwait(false);
                    try
                    {
                        client.Client.Shutdown(SocketShutdown.Send);
                    }
                    catch (SocketException)
                    {
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or SocketException)
                {
                }
            }
        }

        static async Task<RecordedRequest?> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
        {
            var header = new List<byte>(512);
            var one = new byte[1];
            while (true)
            {
                int read = await stream.ReadAsync(one.AsMemory(0, 1), ct).ConfigureAwait(false);
                if (read == 0)
                    return null;
                header.Add(one[0]);
                int count = header.Count;
                if (count >= 4 &&
                    header[count - 4] == (byte)'\r' && header[count - 3] == (byte)'\n' &&
                    header[count - 2] == (byte)'\r' && header[count - 1] == (byte)'\n')
                    break;
                if (count > 65536)
                    return null;
            }

            string headerText = Encoding.ASCII.GetString(header.ToArray());
            string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            string[] requestLine = lines[0].Split(' ');
            string method = requestLine.Length > 0 ? requestLine[0] : string.Empty;
            string path = requestLine.Length > 1 ? requestLine[1] : string.Empty;
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                    headers[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim();
            }

            int contentLength = 0;
            if (headers.TryGetValue("Content-Length", out string? lengthText))
                int.TryParse(lengthText, out contentLength);
            byte[] body = new byte[contentLength];
            int offset = 0;
            while (offset < contentLength)
            {
                int read = await stream.ReadAsync(body.AsMemory(offset, contentLength - offset), ct).ConfigureAwait(false);
                if (read == 0)
                    break;
                offset += read;
            }
            return new RecordedRequest(method, path, headers, Encoding.UTF8.GetString(body, 0, offset));
        }

        public void Dispose()
        {
            _cts.Cancel();
            try
            {
                _listener.Stop();
            }
            catch (SocketException)
            {
            }
            try
            {
                _acceptLoop.Wait(1000);
            }
            catch (AggregateException)
            {
            }
            _cts.Dispose();
        }
    }
}
