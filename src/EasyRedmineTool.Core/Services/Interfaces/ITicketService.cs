namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Tickets;

public interface ITicketService
{
    Task<IReadOnlyList<IssueDto>> GetMyOpenIssuesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default);

    Task<TicketListLoadResult> GetTicketsForListAsync(
        RedmineConnection connection,
        TicketLoadFilter filter,
        CancellationToken cancellationToken = default);

    Task<IssueDto?> GetIssueByIdAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default);

    void InvalidateTimeEntryCache();
}

