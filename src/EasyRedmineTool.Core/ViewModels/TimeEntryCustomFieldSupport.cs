namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>The custom fields of a booking form.</summary>
public static class TimeEntryCustomFieldSupport
{
    public static IReadOnlyList<TimeEntryCustomFieldRowViewModel> CreateRows(
        IReadOnlyList<TimeEntryCustomFieldValueDto> recentValues,
        AppSettings settings,
        IReadOnlyList<TimeEntryCustomFieldValueDto>? existingValues = null) =>
        TimeEntryCustomFields.Merge(settings.TimeEntryCustomFieldDefaults, recentValues, existingValues)
            .Select(field => new TimeEntryCustomFieldRowViewModel(
                field.Id,
                field.Name,
                // The time entry API does not tell us whether a field is required for this
                // ticket, so fields are optional here and Redmine validates on submit.
                isRequired: false,
                hasPossibleValues: false,
                possibleValues: [],
                value: field.Value))
            .ToList();

    public static LocalizedMessage? Validate(IEnumerable<TimeEntryCustomFieldRowViewModel> rows)
    {
        foreach (var row in rows)
        {
            if (row.IsRequired && string.IsNullOrWhiteSpace(row.Value))
            {
                return LocalizedMessage.FromKey(TextKeys.CustomFieldRequired, row.Name);
            }
        }

        return null;
    }

    /// <summary>True when a server error message names one of the custom fields.</summary>
    public static bool MentionsField(string? message, IEnumerable<TimeEntryCustomFieldRowViewModel> rows) =>
        !string.IsNullOrWhiteSpace(message)
        && rows.Any(row => !string.IsNullOrWhiteSpace(row.Name) && message.Contains(row.Name, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<TimeEntryCustomFieldValue> BuildValues(IEnumerable<TimeEntryCustomFieldRowViewModel> rows) =>
        rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Value))
            .Select(row => new TimeEntryCustomFieldValue
            {
                Id = row.Id,
                Value = row.Value.Trim()
            })
            .ToList();

    public static void SaveDefaults(IAppSettingsService settingsService, IEnumerable<TimeEntryCustomFieldRowViewModel> rows)
    {
        var defaults = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Value))
            .Select(row => new TimeEntryCustomFieldDefault
            {
                Id = row.Id,
                Name = row.Name,
                Value = row.Value.Trim()
            })
            .ToList();

        if (defaults.Count == 0)
        {
            return;
        }

        settingsService.Update(settings => settings with { TimeEntryCustomFieldDefaults = defaults });
    }
}
