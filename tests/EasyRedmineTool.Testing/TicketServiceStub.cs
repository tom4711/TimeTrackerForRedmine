namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Every request succeeds without data.</summary>
public class TicketServiceStub : ITicketService
{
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

    public virtual Task<IssueDetailsDto?> GetIssueDetailsAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IssueDetailsDto?>(null);

    public virtual Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<IssueDto>>([]);

    public virtual Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProjectDto>>([]);

    public virtual Task<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>> GetTicketsByProjectAsync(
        RedmineConnection connection,
        IReadOnlyList<int> projectIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>>(new Dictionary<int, IReadOnlyList<IssueDto>>());

    public virtual void InvalidateTimeEntryCache()
    {
    }
}
