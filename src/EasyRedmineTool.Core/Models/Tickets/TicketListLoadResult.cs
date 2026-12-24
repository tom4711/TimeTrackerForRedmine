namespace EasyRedmineTool.Core.Models.Tickets;

public class TicketListLoadResult
{
    public IReadOnlyList<IssueDto> Tickets { get; init; } = [];

    public int OpenTicketCount { get; init; }

    public int TimeEntryTicketCount { get; init; }

    /// <summary>Tickets with own bookings that the server did not return, for example because they became private.</summary>
    public int MissingTicketCount { get; init; }
}
