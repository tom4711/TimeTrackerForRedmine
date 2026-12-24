namespace EasyRedmineTool.Core.Models.Projects;

using EasyRedmineTool.Core.Models.Tickets;

using System.Text.Json;
using System.Text.Json.Serialization;

public sealed record ProjectCustomFieldDto : NamedEntityDto
{
    /// <summary>Trimmed values without empty ones; fields with multiple selection can have several.</summary>
    [JsonPropertyName("value")]
    [JsonConverter(typeof(JsonValuesConverter))]
    public IReadOnlyList<string> Values { get => field ?? []; init; } = [];
}

/// <summary>Reads a single value of any kind as well as a list of them.</summary>
public sealed class JsonValuesConverter : JsonConverter<IReadOnlyList<string>>
{
    public override IReadOnlyList<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        IEnumerable<JsonElement> values = root.ValueKind == JsonValueKind.Array ? root.EnumerateArray() : [root];
        return values.Select(ToText).Where(text => text.Length > 0).ToList();
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<string> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value) writer.WriteStringValue(item);
        writer.WriteEndArray();
    }

    private static string ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => string.Empty,
        JsonValueKind.String => value.GetString()!.Trim(),
        _ => value.GetRawText()
    };
}
