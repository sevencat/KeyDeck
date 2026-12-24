using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using KeyDeck.Core.Ai;

namespace KeyDeck.Ai;

/// <summary>User-facing AI request failure; messages never include the API key.</summary>
public sealed class AiChatException : Exception
{
    public AiChatException(string message)
        : base(message)
    {
    }

    public AiChatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class AiChatRequest
{
    public required string BaseUrl { get; init; }

    public required string ApiKey { get; init; }

    public required string Model { get; init; }

    public double Temperature { get; init; } = 0.7;

    public int MaxTokens { get; init; } = AiOptions.DefaultMaxTokens;

    public required IReadOnlyList<ChatRequestMessage> Messages { get; init; }
}

public sealed record AiChatResponse(string Text, string? FinishReason);

/// <summary>
/// Minimal OpenAI-compatible /chat/completions client with SSE streaming. Incremental
/// deltas are forwarded to <c>onDelta</c>; cancellation stops reading immediately.
/// </summary>
public sealed class OpenAiChatClient : IDisposable
{
    readonly HttpClient _http;
    readonly bool _ownsHttp;

    public OpenAiChatClient(HttpClient? httpClient = null)
    {
        if (httpClient is null)
        {
            _http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            _ownsHttp = true;
        }
        else
        {
            _http = httpClient;
            _ownsHttp = false;
        }
    }

    public static Uri BuildEndpointUri(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new AiChatException("请先配置 Base URL。");
        string trimmed = baseUrl.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new AiChatException("Base URL 必须是有效的 http/https 地址。");

        string path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            return uri;

        var builder = new UriBuilder(uri)
        {
            Path = path + "/chat/completions",
            Fragment = string.Empty,
        };
        return builder.Uri;
    }

    public async Task<AiChatResponse> StreamChatAsync(
        AiChatRequest request,
        Action<string>? onDelta = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Uri endpoint = BuildEndpointUri(request.BaseUrl);
        if (string.IsNullOrWhiteSpace(request.ApiKey))
            throw new AiChatException("未配置 API Key。");
        if (string.IsNullOrWhiteSpace(request.Model))
            throw new AiChatException("未配置模型名。");

        var payload = new ChatCompletionRequest
        {
            Model = request.Model.Trim(),
            Messages = request.Messages.ToList(),
            Temperature = request.Temperature,
            MaxTokens = request.MaxTokens,
            Stream = true,
        };
        string json = JsonSerializer.Serialize(payload, AiJsonContext.Default.ChatCompletionRequest);

        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey.Trim());
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        message.Content = new StringContent(json, Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new AiChatException($"无法连接 AI 服务：{SanitizeError(ex.Message, request.ApiKey)}", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiChatException("AI 请求超时。", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                string detail = await ReadErrorDetailAsync(response, request.ApiKey, cancellationToken).ConfigureAwait(false);
                throw new AiChatException($"AI 请求失败（HTTP {(int)response.StatusCode}）：{detail}");
            }

            string? mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.Equals(mediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
                return await ReadNonStreamingAsync(response, request.ApiKey, onDelta, cancellationToken).ConfigureAwait(false);

            var builder = new StringBuilder();
            string? finishReason = null;
            try
            {
                await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                while (true)
                {
                    string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                    if (line is null) break;
                    if (line.Length == 0 || line[0] == ':') continue;
                    if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                    string data = line[5..].Trim();
                    if (data.Length == 0) continue;
                    if (string.Equals(data, "[DONE]", StringComparison.Ordinal)) break;

                    ChatCompletionChunk? chunk = TryParseChunk(data);
                    if (chunk is null) continue;
                    if (!string.IsNullOrWhiteSpace(chunk.Error?.Message))
                        throw new AiChatException($"AI 服务返回错误：{SanitizeError(chunk.Error.Message, request.ApiKey)}");
                    if (chunk.Choices is null || chunk.Choices.Count == 0) continue;

                    ChatCompletionChoice choice = chunk.Choices[0];
                    if (!string.IsNullOrEmpty(choice.FinishReason))
                        finishReason = choice.FinishReason;
                    string? delta = choice.Delta?.Content;
                    if (!string.IsNullOrEmpty(delta))
                    {
                        builder.Append(delta);
                        onDelta?.Invoke(delta);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (IOException ex)
            {
                throw new AiChatException($"读取 AI 响应失败：{SanitizeError(ex.Message, request.ApiKey)}", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new AiChatException($"读取 AI 响应失败：{SanitizeError(ex.Message, request.ApiKey)}", ex);
            }

            return new AiChatResponse(builder.ToString(), finishReason);
        }
    }

    async Task<AiChatResponse> ReadNonStreamingAsync(
        HttpResponseMessage response,
        string apiKey,
        Action<string>? onDelta,
        CancellationToken cancellationToken)
    {
        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }

        ChatCompletionChunk? chunk = TryParseChunk(body);
        if (!string.IsNullOrWhiteSpace(chunk?.Error?.Message))
            throw new AiChatException($"AI 服务返回错误：{SanitizeError(chunk.Error.Message, apiKey)}");
        ChatCompletionChoice? choice = chunk?.Choices?.FirstOrDefault();
        string? content = choice?.Message?.Content;
        if (string.IsNullOrEmpty(content))
            throw new AiChatException("AI 服务返回了无法识别的响应。");
        onDelta?.Invoke(content);
        return new AiChatResponse(content, choice?.FinishReason);
    }

    static async Task<string> ReadErrorDetailAsync(
        HttpResponseMessage response,
        string apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            char[] buffer = new char[2048];
            int read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            string raw = new string(buffer, 0, read);
            ChatCompletionChunk? parsed = TryParseChunk(raw);
            string detail = !string.IsNullOrWhiteSpace(parsed?.Error?.Message)
                ? parsed.Error.Message!
                : raw;
            return SanitizeError(detail, apiKey);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            return SanitizeError(response.ReasonPhrase, apiKey);
        }
    }

    static ChatCompletionChunk? TryParseChunk(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, AiJsonContext.Default.ChatCompletionChunk);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static string SanitizeError(string? message, string? apiKey)
    {
        string text = (message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (!string.IsNullOrEmpty(apiKey))
            text = text.Replace(apiKey.Trim(), "***", StringComparison.Ordinal);
        if (text.Length > 300)
            text = text[..300] + "…";
        return text.Length == 0 ? "未知错误" : text;
    }

    public void Dispose()
    {
        if (_ownsHttp)
            _http.Dispose();
    }
}
