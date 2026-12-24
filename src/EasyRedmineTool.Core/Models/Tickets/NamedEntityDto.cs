namespace EasyRedmineTool.Core.Models.Tickets;

public record NamedEntityDto
{
    public int Id { get; init; }
    public string Name { get; init => field = value ?? string.Empty; } = string.Empty;
}
