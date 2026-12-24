namespace EasyRedmineTool.Core.Models.Tickets;

using EasyRedmineTool.Core.Localization;

public sealed class TicketStatusFilterSelection
{
    private TicketStatusFilterSelection(TicketStatusFilterKind kind, int? statusId, string? statusName, LocalizedMessage label)
    {
        Kind = kind;
        StatusId = statusId;
        StatusName = statusName;
        Label = label;
    }

    public TicketStatusFilterKind Kind { get; }

    public int? StatusId { get; }

    /// <summary>The server's name of a specific status, if it is known.</summary>
    public string? StatusName { get; }

    /// <summary>The status name; the three built-in choices follow the UI language.</summary>
    public LocalizedMessage Label { get; }

    public static TicketStatusFilterSelection All { get; } =
        new(TicketStatusFilterKind.All, null, null, LocalizedMessage.FromKey(TextKeys.TicketsStatusOptionAll));

    public static TicketStatusFilterSelection Open { get; } =
        new(TicketStatusFilterKind.Open, null, null, LocalizedMessage.FromKey(TextKeys.TicketsStatusOptionOpen));

    public static TicketStatusFilterSelection Closed { get; } =
        new(TicketStatusFilterKind.Closed, null, null, LocalizedMessage.FromKey(TextKeys.TicketsStatusOptionClosed));

    public static TicketStatusFilterSelection FromStatus(StatusDto status) =>
        new(TicketStatusFilterKind.Specific, status.Id, status.Name, LocalizedMessage.Literal(status.Name));

    public static TicketStatusFilterSelection? TryCreate(TicketStatusFilterKind kind, int? statusId, string? statusName)
    {
        return kind switch
        {
            TicketStatusFilterKind.All => All,
            TicketStatusFilterKind.Open => Open,
            TicketStatusFilterKind.Closed => Closed,
            TicketStatusFilterKind.Specific when statusId.HasValue && !string.IsNullOrWhiteSpace(statusName) =>
                new(TicketStatusFilterKind.Specific, statusId.Value, statusName, LocalizedMessage.Literal(statusName)),
            TicketStatusFilterKind.Specific when statusId.HasValue =>
                new(TicketStatusFilterKind.Specific, statusId.Value, null, LocalizedMessage.FromKey(TextKeys.TicketsStatusNumber, statusId.Value)),
            _ => null
        };
    }
}
