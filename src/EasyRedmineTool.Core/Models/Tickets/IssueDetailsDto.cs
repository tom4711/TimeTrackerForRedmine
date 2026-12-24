namespace EasyRedmineTool.Core.Models.Tickets;

using System.Text.Json.Serialization;

/// <summary>Everything about one ticket. Kept apart from <see cref="IssueDto"/>, which is written to the ticket cache.</summary>
public sealed record IssueDetailsDto : IssueDto
{
    public string Description { get; init => field = value ?? string.Empty; } = string.Empty;
    public NamedEntityDto? Author { get; init; }
    public NamedEntityDto? Category { get; init; }

    [JsonPropertyName("fixed_version")]
    public NamedEntityDto? FixedVersion { get; init; }

    [JsonPropertyName("start_date")]
    public string? StartDate { get; init; }

    [JsonPropertyName("created_on")]
    public DateTimeOffset? CreatedOn { get; init; }

    [JsonPropertyName("updated_on")]
    public DateTimeOffset? UpdatedOn { get; init; }
}

public class IssueDetailsResponse
{
    public IssueDetailsDto? Issue { get; set; }
}
