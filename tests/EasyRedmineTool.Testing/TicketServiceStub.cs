namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Every request succeeds without data.</summary>
public class TicketServiceStub : ITicketService
{
    public virtual Task<IReadOnlyList<IssueDto>> GetMyOpenIssuesAsync(
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<IssueDto>>([]);

    public virtual Task<TicketListLoadResult> GetTicketsForListAsync(
        string baseUrl,
        string apiKey,
        TicketLoadFilter filter,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TicketListLoadResult());

    public virtual Task<IssueDto?> GetIssueByIdAsync(
        string baseUrl,
        string apiKey,
        int issueId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IssueDto?>(null);

    public virtual Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StatusDto>>([]);

    public virtual void InvalidateTimeEntryCache()
    {
    }
}
