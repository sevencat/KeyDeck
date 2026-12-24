using System.Text.Json.Serialization;
using KeyDeck.Core.Configuration;

namespace KeyDeck.Core.Configuration;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(LayoutConfig))]
[JsonSerializable(typeof(PanelConfig))]
[JsonSerializable(typeof(PanelTab))]
[JsonSerializable(typeof(ShortcutItem))]
[JsonSerializable(typeof(PanelItemKind))]
[JsonSerializable(typeof(PanelWindowState))]
public partial class KeyDeckJsonContext : JsonSerializerContext
{
}
