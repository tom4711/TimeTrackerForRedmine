namespace EasyRedmineTool.Core.Models.Projects;

using System.Text.Json.Serialization;

public class ProjectListResponse
{
    public List<ProjectDto> Projects { get; set; } = [];

    [JsonPropertyName("total_count")]
    public int TotalCount { get; set; }

    public int Offset { get; set; }
    public int Limit { get; set; }
}
