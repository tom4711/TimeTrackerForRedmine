namespace EasyRedmineTool.Core.Configuration;

/// <summary>What the team board of a connection shows and how its project list is filtered.</summary>
public sealed record TeamBoardSelection
{
    public IReadOnlyList<int> ProjectIds { get; init => field = [.. value ?? []]; } = [];

    /// <summary>Single tickets shown in addition to those of the projects.</summary>
    public IReadOnlyList<int> TicketIds { get; init => field = [.. value ?? []]; } = [];

    /// <summary>Language-independent key of the project field to filter by; null shows every project.</summary>
    public string? FilterField { get; init; }
    public string? FilterValue { get; init; }
}
