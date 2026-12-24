namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;

public interface ITicketService
{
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

    Task<IssueDetailsDto?> GetIssueDetailsAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default);

    /// <summary>The tickets that exist and are readable, in the order of the ids.</summary>
    Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default);

    /// <summary>The tickets per project id. A project whose tickets are not readable for this user is missing.</summary>
    Task<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>> GetTicketsByProjectAsync(
        RedmineConnection connection,
        IReadOnlyList<int> projectIds,
        CancellationToken cancellationToken = default);

    void InvalidateTimeEntryCache();
}

