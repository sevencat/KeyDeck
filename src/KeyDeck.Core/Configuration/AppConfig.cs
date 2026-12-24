using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyDeck.Core.Configuration;

[JsonConverter(typeof(LayoutModeJsonConverter))]
public enum LayoutMode
{
    LeftRight,
    TopBottom,
}

public sealed class LayoutModeJsonConverter : JsonConverter<LayoutMode>
{
    public override LayoutMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String) return LayoutMode.LeftRight;
        string? value = reader.GetString();
        return Enum.TryParse(value, ignoreCase: true, out LayoutMode mode) && Enum.IsDefined(mode)
            ? mode
            : LayoutMode.LeftRight;
    }

    public override void Write(Utf8JsonWriter writer, LayoutMode value, JsonSerializerOptions options)
        => writer.WriteStringValue(value == LayoutMode.TopBottom ? "TopBottom" : "LeftRight");
}

public sealed class LayoutConfig
{
    public const double DefaultSplitRatio = 340d / (340d + 480d);

    public LayoutMode Mode { get; set; } = LayoutMode.LeftRight;

    /// <summary>主区域占比（左右布局为宽度占比，上下布局为高度占比），范围 0.2 ~ 0.8。</summary>
    public double SplitRatio { get; set; } = DefaultSplitRatio;

    [JsonIgnore]
    public double ClampedSplitRatio => double.IsFinite(SplitRatio) ? Math.Clamp(SplitRatio, 0.2, 0.8) : DefaultSplitRatio;
}

public sealed class AppConfig
{
    public LayoutConfig Layout { get; set; } = new();

    public PanelConfig Panel { get; set; } = new();

    public void Normalize()
    {
        if (Layout is null) Layout = new LayoutConfig();
        if (Panel is null) Panel = new PanelConfig();
        Panel.Normalize();
    }
}
