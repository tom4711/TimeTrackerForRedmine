namespace EasyRedmineTool.Core.Models.TimeEntries;

/// <summary>The booked hours of one ISO week, with the tickets ordered by hours.</summary>
public sealed record WeekSummary(int Year, int Week, double Hours, IReadOnlyList<TicketHours> Tickets);

/// <param name="Subject">Null when neither the time entry nor the ticket cache knows it.</param>
public sealed record TicketHours(int IssueId, string? Subject, double Hours);
