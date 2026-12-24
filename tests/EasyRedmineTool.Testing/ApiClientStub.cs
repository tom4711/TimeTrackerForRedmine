namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;

/// <summary>Every request fails, so a test notices requests it did not plan for.</summary>
public class ApiClientStub : IEasyRedmineApiClient
{
    public virtual Task<int?> GetCurrentUserIdAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<IssueDto>> GetProjectIssuesAsync(
        RedmineConnection connection,
        int projectId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        RedmineConnection connection,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IssueResponse?> GetIssueByIdAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IssueDetailsDto?> GetIssueDetailsAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");
}
