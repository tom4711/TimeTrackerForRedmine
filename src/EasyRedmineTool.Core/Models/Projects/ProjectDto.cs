namespace EasyRedmineTool.Core.Models.Projects;

using EasyRedmineTool.Core.Models.Tickets;

using System.Text.Json.Serialization;

public sealed record ProjectDto : NamedEntityDto
{
    public const int StatusActive = 1;
    public const int StatusClosed = 5;
    public const int StatusArchived = 9;

    public string Identifier { get; init => field = value ?? string.Empty; } = string.Empty;

    /// <summary>One of the constants above; 0 when the server does not say.</summary>
    public int Status { get; init; }

    /// <summary>Null when the server does not say.</summary>
    [JsonPropertyName("is_public")]
    public bool? IsPublic { get; init; }

    public NamedEntityDto? Parent { get; init; }

    [JsonPropertyName("custom_fields")]
    public IReadOnlyList<ProjectCustomFieldDto> CustomFields { get => field ?? []; init; } = [];
}
