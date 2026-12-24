namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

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

    /// <summary>What Redmine gets; empty fields are left out.</summary>
    public static IReadOnlyList<TimeEntryCustomFieldValue> ToRequest(IEnumerable<TimeEntryCustomFieldDefault> fields) =>
        [.. fields.Where(IsFilled).Select(field => new TimeEntryCustomFieldValue { Id = field.Id, Value = field.Value })];

    /// <summary>Offers the filled fields again in the next form.</summary>
    public static void SaveDefaults(IAppSettingsService settingsService, IEnumerable<TimeEntryCustomFieldDefault> fields)
    {
        IReadOnlyList<TimeEntryCustomFieldDefault> filled = [.. fields.Where(IsFilled)];
        if (filled.Count > 0) settingsService.Update(settings => settings with { TimeEntryCustomFieldDefaults = filled });
    }

    private static bool IsFilled(TimeEntryCustomFieldDefault field) => !string.IsNullOrWhiteSpace(field.Value);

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
