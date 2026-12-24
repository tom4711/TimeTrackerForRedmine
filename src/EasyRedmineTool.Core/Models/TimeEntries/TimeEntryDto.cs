namespace EasyRedmineTool.Core.Models.TimeEntries;

using System.Text.Json.Serialization;

public class TimeEntryDto
{
    public int Id { get; set; }

    [JsonPropertyName("issue_id")]
    public int IssueId { get; set; }

    public TimeEntryIssueDto? Issue { get; set; }

    public double Hours { get; set; }

    [JsonPropertyName("spent_on")]
    public string SpentOn { get; set; } = string.Empty;

    [JsonPropertyName("activity_id")]
    public int ActivityId { get; set; }

    public TimeEntryActivityDto? Activity { get; set; }

    public string Comments { get; set; } = string.Empty;

    [JsonPropertyName("custom_fields")]
    public List<TimeEntryCustomFieldValueDto> CustomFields { get; set; } = [];

    public int GetIssueId() => Issue?.Id ?? IssueId;
}
