namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Every request succeeds without data.</summary>
public class TicketServiceStub : ITicketService
{
    public virtual Task<IReadOnlyList<IssueDto>> GetMyOpenIssuesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<IssueDto>>([]);

    public virtual Task<TicketListLoadResult> GetTicketsForListAsync(
        RedmineConnection connection,
        TicketLoadFilter filter,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TicketListLoadResult());

    public virtual Task<IssueDto?> GetIssueByIdAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IssueDto?>(null);

    public virtual Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StatusDto>>([]);

    public virtual void InvalidateTimeEntryCache()
    {
    }
}
