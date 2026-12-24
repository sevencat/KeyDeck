namespace KeyDeck.Core.Ai;

/// <summary>Non-secret AI chat settings persisted in AppSettings (the API key lives in Secrets).</summary>
public sealed class AiOptions
{
    public const double MinTemperature = 0d;
    public const double MaxTemperature = 2d;
    public const int DefaultMaxTokens = 2048;
    public const int MaxAllowedTokens = 32768;

    public string BaseUrl { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string SystemPrompt { get; set; } = "你是一个简洁、准确的中文助手。";

    public double Temperature { get; set; } = 0.7;

    public int MaxTokens { get; set; } = DefaultMaxTokens;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(Model);

    public AiOptions Normalize()
    {
        double temperature = double.IsNaN(Temperature) || double.IsInfinity(Temperature)
            ? 0.7
            : Math.Clamp(Temperature, MinTemperature, MaxTemperature);
        int maxTokens = MaxTokens <= 0
            ? DefaultMaxTokens
            : Math.Min(MaxTokens, MaxAllowedTokens);
        return new AiOptions
        {
            BaseUrl = (BaseUrl ?? string.Empty).Trim(),
            Model = (Model ?? string.Empty).Trim(),
            SystemPrompt = (SystemPrompt ?? string.Empty).Trim(),
            Temperature = temperature,
            MaxTokens = maxTokens,
        };
    }
}
