using System.Text;
using System.Text.Json;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// Reflection-free JSON codec for script data values (long, double, string, Array, Map, Object).
/// Used by <c>DataRead</c>/<c>DataWrite</c> so script values can persist as JSON in the ScriptData store.
/// </summary>
internal static class AhkJson
{
    public static string Serialize(object? value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WriteValue(writer, value);
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>Parses JSON into AHK values; non-JSON text is returned as-is.</summary>
    public static object? Deserialize(string? json)
    {
        if (json is null)
            return string.Empty;
        if (json.Length == 0)
            return string.Empty;

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return ReadElement(document.RootElement);
        }
        catch (JsonException)
        {
            return json;
        }
    }

    static void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case long integer:
                writer.WriteNumberValue(integer);
                break;
            case double floating:
                if (double.IsNaN(floating) || double.IsInfinity(floating))
                    writer.WriteStringValue(AhkValueOps.ToStringValue(floating));
                else
                    writer.WriteNumberValue(floating);
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case AhkArray array:
                writer.WriteStartArray();
                for (int i = 1; i <= array.Length; i++)
                    WriteValue(writer, array.Get(i));
                writer.WriteEndArray();
                break;
            case AhkMap map:
                writer.WriteStartObject();
                foreach (KeyValuePair<object?, object?> entry in map.Entries)
                    WriteProperty(writer, AhkValueOps.ToDisplayString(entry.Key), entry.Value);
                writer.WriteEndObject();
                break;
            case AhkObject obj:
                writer.WriteStartObject();
                foreach (KeyValuePair<string, object?> property in obj.EnumerateOwnProperties())
                    WriteProperty(writer, property.Key, property.Value);
                writer.WriteEndObject();
                break;
            default:
                writer.WriteStringValue(AhkValueOps.ToDisplayString(value));
                break;
        }
    }

    static void WriteProperty(Utf8JsonWriter writer, string name, object? value)
    {
        writer.WritePropertyName(name);
        WriteValue(writer, value);
    }

    static object? ReadElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return string.Empty;

            case JsonValueKind.True:
                return 1L;

            case JsonValueKind.False:
                return 0L;

            case JsonValueKind.String:
                return element.GetString() ?? string.Empty;

            case JsonValueKind.Number:
                if (element.TryGetInt64(out long integer))
                    return integer;
                return element.GetDouble();

            case JsonValueKind.Array:
            {
                var array = new AhkArray();
                foreach (JsonElement item in element.EnumerateArray())
                    array.Push(ReadElement(item));
                return array;
            }

            case JsonValueKind.Object:
            {
                var map = new AhkMap();
                foreach (JsonProperty property in element.EnumerateObject())
                    map.Set(property.Name, ReadElement(property.Value));
                return map;
            }

            default:
                return string.Empty;
        }
    }
}
