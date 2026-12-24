namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;

using TicketAssigneeFilter = EasyRedmineTool.Core.Models.Tickets.TicketAssigneeFilter;
using TicketStatusFilterKind = EasyRedmineTool.Core.Models.Tickets.TicketStatusFilterKind;

/// <summary>Sends calls for the demo address to the in-memory demo and everything else to the real server.</summary>
public sealed class DemoAwareRedmineApiClient(IEasyRedmineApiClient server, IEasyRedmineApiClient demo) : IEasyRedmineApiClient
{
    private IEasyRedmineApiClient For(RedmineConnection connection) => connection.IsDemo ? demo : server;

    public Task<int?> GetCurrentUserIdAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        For(connection).GetCurrentUserIdAsync(connection, cancellationToken);

    public Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        For(connection).GetIssueStatusesAsync(connection, cancellationToken);

    public Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        For(connection).GetProjectsAsync(connection, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetProjectIssuesAsync(
        RedmineConnection connection,
        int projectId,
        CancellationToken cancellationToken = default) =>
        For(connection).GetProjectIssuesAsync(connection, projectId, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        RedmineConnection connection,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default) =>
        For(connection).GetIssuesAsync(connection, assigneeFilter, statusKind, statusId, cancellationToken);

    public Task<IssueResponse?> GetIssueByIdAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
        For(connection).GetIssueByIdAsync(connection, issueId, cancellationToken);

    public Task<IssueDetailsDto?> GetIssueDetailsAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
        For(connection).GetIssueDetailsAsync(connection, issueId, cancellationToken);

    public Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default) =>
        For(connection).GetAllMyTimeEntriesAsync(connection, from, to, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default) =>
        For(connection).GetIssuesByIdsAsync(connection, issueIds, cancellationToken);

    public Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        For(connection).GetTimeEntryActivitiesAsync(connection, issueId, projectId, cancellationToken);

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        For(connection).GetRecentTimeEntryCustomFieldValuesAsync(connection, issueId, projectId, cancellationToken);

    public Task CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        For(connection).CreateTimeEntryAsync(connection, request, cancellationToken);

    public Task UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        For(connection).UpdateTimeEntryAsync(connection, timeEntryId, request, cancellationToken);

    public Task DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        For(connection).DeleteTimeEntryAsync(connection, timeEntryId, cancellationToken);
}
