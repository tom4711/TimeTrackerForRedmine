namespace EasyRedmineTool.Core.Models.SeriesBooking;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Tickets;

/// <summary>Exactly what the user confirmed; later input in the form does not change it.</summary>
/// <param name="ConflictCount">How many of the days already have an entry on this ticket.</param>
public sealed record SeriesBookingRequest(
    IssueDto Ticket,
    int ActivityId,
    double Hours,
    string Comments,
    IReadOnlyList<TimeEntryCustomFieldDefault> CustomFields,
    IReadOnlyList<DateTime> Dates,
    int ConflictCount);
