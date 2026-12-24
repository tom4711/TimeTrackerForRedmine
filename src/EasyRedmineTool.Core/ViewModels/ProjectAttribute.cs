namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Projects;

/// <summary>
/// Something the project list can be filtered by. The keys and values are stored in the settings, so they do not
/// depend on the language; the labels do.
/// </summary>
internal sealed record ProjectAttribute(string Key, Func<string> Label, string Value, Func<string> ValueLabel)
{
    private static readonly string[] StandardKeys = ["name", "identifier", "status", "public", "parent"];

    /// <summary>Redmine's own fields come first, in this order; custom fields share the last position.</summary>
    public int Position => Array.IndexOf(StandardKeys, Key) is >= 0 and var index ? index : StandardKeys.Length;

    public static IReadOnlyList<ProjectAttribute> Of(ProjectDto project)
    {
        var attributes = new List<ProjectAttribute>();
        Add("name", TextKeys.BoardFieldName, project.Name);
        Add("identifier", TextKeys.BoardFieldIdentifier, project.Identifier);
        if (project.Status > 0)
        {
            attributes.Add(new("status", Text(TextKeys.BoardFieldStatus), $"{project.Status}", project.Status switch
            {
                ProjectDto.StatusActive => Text(TextKeys.BoardProjectActive),
                ProjectDto.StatusClosed => Text(TextKeys.BoardProjectClosed),
                ProjectDto.StatusArchived => Text(TextKeys.BoardProjectArchived),
                _ => () => UiText.Instance.Get(TextKeys.TicketsStatusNumber, project.Status)
            }));
        }

        if (project.IsPublic is { } isPublic)
        {
            attributes.Add(new("public", Text(TextKeys.BoardFieldPublic), isPublic ? "true" : "false",
                Text(isPublic ? TextKeys.BoardYes : TextKeys.BoardNo)));
        }

        Add("parent", TextKeys.BoardFieldParent, project.Parent?.Name);
        attributes.AddRange(
            from field in project.CustomFields
            from value in field.Values
            select new ProjectAttribute($"cf_{field.Id}", () => field.Name, value, () => value));
        return attributes;

        void Add(string key, string labelKey, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) attributes.Add(new(key, Text(labelKey), value, () => value));
        }
    }

    private static Func<string> Text(string key) => () => UiText.Instance[key];
}
