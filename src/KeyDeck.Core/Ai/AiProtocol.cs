using System.Text.Json.Serialization;

namespace KeyDeck.Core.Ai;

/// <summary>OpenAI-compatible /chat/completions request message.</summary>
public sealed class ChatRequestMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

public sealed class ChatCompletionRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("messages")]
    public List<ChatRequestMessage> Messages { get; set; } = [];

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; } = 0.7;

    [JsonPropertyName("max_tokens")]
    public int MaxTokens { get; set; } = AiOptions.DefaultMaxTokens;

    [JsonPropertyName("stream")]
    public bool Stream { get; set; } = true;
}

/// <summary>One parsed SSE chunk or non-streaming response body.</summary>
public sealed class ChatCompletionChunk
{
    [JsonPropertyName("choices")]
    public List<ChatCompletionChoice>? Choices { get; set; }

    [JsonPropertyName("error")]
    public ChatCompletionError? Error { get; set; }
}

public sealed class ChatCompletionChoice
{
    [JsonPropertyName("delta")]
    public ChatCompletionDelta? Delta { get; set; }

    [JsonPropertyName("message")]
    public ChatCompletionMessage? Message { get; set; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }
}

public sealed class ChatCompletionDelta
{
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }
}

public sealed class ChatCompletionMessage
{
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }
}

public sealed class ChatCompletionError
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }
}
