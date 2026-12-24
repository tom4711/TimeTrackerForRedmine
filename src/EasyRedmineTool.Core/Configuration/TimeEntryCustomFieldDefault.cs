namespace EasyRedmineTool.Core.Configuration;

public record TimeEntryCustomFieldDefault
{
    public int Id { get; init; }

    public string Name { get; init => field = value ?? string.Empty; } = string.Empty;

    public string Value { get; init => field = value ?? string.Empty; } = string.Empty;
}
