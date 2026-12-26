namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;

public sealed record TicketDetailsField(string Label, string Value);

/// <summary>One ticket to read, rendered in the language in which it was opened.</summary>
public sealed class TicketDetailsViewModel(IssueDetailsDto ticket, TimeZoneInfo timeZone)
{
    private const string Missing = "–";

    public string IdLabel => $"#{ticket.Id}";
    public string Subject => ticket.Subject;
    public string Description { get; } = string.IsNullOrWhiteSpace(ticket.Description) ? Missing : ticket.Description.Trim();

    public IReadOnlyList<TicketDetailsField> Fields { get; } =
    [
        Field(TextKeys.TicketDetailsProject, ticket.Project?.Name),
        Field(TextKeys.TicketDetailsStatus, ticket.Status?.Name),
        Field(TextKeys.TicketDetailsTracker, ticket.Tracker?.Name),
        Field(TextKeys.TicketDetailsPriority, ticket.Priority?.Name),
        Field(TextKeys.TicketDetailsAssignee, ticket.AssignedTo?.Name),
        Field(TextKeys.TicketDetailsAuthor, ticket.Author?.Name),
        Field(TextKeys.TicketDetailsCategory, ticket.Category?.Name),
        Field(TextKeys.TicketDetailsVersion, ticket.FixedVersion?.Name),
        Field(TextKeys.TicketDetailsStart, Day(ticket.StartDate)),
        Field(TextKeys.TicketDetailsDue, Day(ticket.DueDate)),
        Field(TextKeys.TicketDetailsCreated, Moment(ticket.CreatedOn, timeZone)),
        Field(TextKeys.TicketDetailsUpdated, Moment(ticket.UpdatedOn, timeZone))
    ];

    private static TicketDetailsField Field(string key, string? value) =>
        new(UiText.Instance[key], string.IsNullOrWhiteSpace(value) ? Missing : value);

    private static string? Day(string? date) =>
        RedmineDates.TryParseSpentOn(date, out var day) ? UiFormats.Date(day) : date;

    private static string? Moment(DateTimeOffset? moment, TimeZoneInfo timeZone) =>
        moment is { } value ? UiFormats.DateAndTime(TimeZoneInfo.ConvertTime(value, timeZone).DateTime) : null;
}
