namespace EasyRedmineTool.Core.Models.Tickets;

using System.Text.Json.Serialization;

public record IssueDto
{
    public int Id { get; init; }
    public string Subject { get; init => field = value ?? string.Empty; } = string.Empty;
    public NamedEntityDto? Project { get; init; }
    public StatusDto? Status { get; init; }
    public NamedEntityDto? Priority { get; init; }
    public NamedEntityDto? Tracker { get; init; }

    [JsonPropertyName("assigned_to")]
    public NamedEntityDto? Assigned_To { get; init; }

    [JsonPropertyName("due_date")]
    public string? Due_Date { get; init; }

    public DateTime? LastTimeEntryOn { get; init; }
}
