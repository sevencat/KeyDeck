using System.Text.Json.Serialization;

namespace KeyDeck.Core.Ai;

[JsonSourceGenerationOptions(
    WriteIndented = false,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AiOptions))]
[JsonSerializable(typeof(ChatCompletionRequest))]
[JsonSerializable(typeof(ChatCompletionChunk))]
public partial class AiJsonContext : JsonSerializerContext
{
}
