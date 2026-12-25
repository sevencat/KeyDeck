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
    /// <summary>旧版默认比例（搜索区 340 : 面板区 480），加载配置时自动迁移到新的默认比例。</summary>
    public const double LegacyDefaultSplitRatio = 340d / (340d + 480d);

    /// <summary>默认比例（搜索区 380 : 面板区 440），比旧版略微加宽左侧搜索区。</summary>
    public const double DefaultSplitRatio = 380d / (380d + 440d);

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
        if (Layout is null)
        {
            Layout = new LayoutConfig();
        }
        else if (Math.Abs(Layout.SplitRatio - LayoutConfig.LegacyDefaultSplitRatio) < 1e-9)
        {
            Layout.SplitRatio = LayoutConfig.DefaultSplitRatio;
        }
        if (Panel is null) Panel = new PanelConfig();
        Panel.Normalize();
    }
}
