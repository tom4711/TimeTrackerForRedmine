namespace EasyRedmineTool.Core.Models.Tickets;

using System.Text.Json.Serialization;

public class IssueListResponse
{
    public List<IssueDto> Issues { get; set; } = [];
    [JsonPropertyName("total_count")]
    public int TotalCount { get; set; }
    public int Offset { get; set; }
    public int Limit { get; set; }
}
