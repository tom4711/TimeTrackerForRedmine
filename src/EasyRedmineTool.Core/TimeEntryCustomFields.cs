namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;

public static class TimeEntryCustomFields
{
    /// <summary>All known fields by name. A filled value of the entry wins over a recent one, that over the default.</summary>
    public static IReadOnlyList<TimeEntryCustomFieldDefault> Merge(
        IReadOnlyList<TimeEntryCustomFieldDefault> defaults,
        IReadOnlyList<TimeEntryCustomFieldValueDto> recentValues,
        IReadOnlyList<TimeEntryCustomFieldValueDto>? existingValues = null)
    {
        var fields = new Dictionary<int, (string Name, string Value)>();
        foreach (var field in defaults)
        {
            fields[field.Id] = (field.Name, field.Value);
        }

        foreach (var value in recentValues.Concat(existingValues ?? []))
        {
            UpsertField(fields, value);
        }

        return
        [
            .. fields
                .OrderBy(field => field.Value.Name)
                .Select(field => new TimeEntryCustomFieldDefault { Id = field.Key, Name = field.Value.Name, Value = field.Value.Value })
        ];
    }

    private static void UpsertField(
        Dictionary<int, (string Name, string Value)> fields,
        TimeEntryCustomFieldValueDto value)
    {
        if (!fields.TryGetValue(value.Id, out var current))
        {
            fields[value.Id] = (value.Name, value.Value ?? string.Empty);
            return;
        }

        var name = string.IsNullOrWhiteSpace(value.Name) ? current.Name : value.Name;
        if (!string.IsNullOrWhiteSpace(value.Value))
        {
            fields[value.Id] = (name, value.Value);
            return;
        }

        fields[value.Id] = (name, current.Value);
    }
}
