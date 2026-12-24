namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Models.Tickets;

using System.Globalization;

public static class TicketSearch
{
    /// <summary>Looks in number, subject and project. An empty search finds everything.</summary>
    public static bool Matches(IssueDto ticket, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var query = text.Trim();
        return ticket.Id.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase)
            || (ticket.Subject?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (ticket.Project?.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
