namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Localization;

using System.Text.Json;

/// <summary>Reads what the user can understand from the body of a failed request.</summary>
internal static class RedmineErrorBody
{
    private const int MaxTextLength = 200;

    public static IReadOnlyList<LocalizedMessage> Parse(string? body)
    {
        var text = (body ?? string.Empty).Trim();
        if (text.Length == 0 || text[0] == '<')
        {
            return [];
        }

        if (text[0] is not ('{' or '['))
        {
            return [LocalizedMessage.Literal(text.Length > MaxTextLength ? text[..MaxTextLength] + "…" : text)];
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && (root.TryGetProperty("errors", out var errors) || root.TryGetProperty("error", out errors))
                    ? [.. ReadTexts(errors).Select(LocalizedMessage.Literal)]
                    : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Redmine sends a list of sentences; plugins may send one sentence or a list per field.</summary>
    private static IEnumerable<string> ReadTexts(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String when element.GetString() is { Length: > 0 } text => [text],
        JsonValueKind.Array => element.EnumerateArray().SelectMany(ReadTexts),
        JsonValueKind.Object => element.EnumerateObject().SelectMany(field => ReadTexts(field.Value).Select(text => $"{field.Name}: {text}")),
        _ => []
    };
}
