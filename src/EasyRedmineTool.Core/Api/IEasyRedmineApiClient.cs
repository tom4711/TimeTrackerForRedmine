namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;

using TicketAssigneeFilter = EasyRedmineTool.Core.Models.Tickets.TicketAssigneeFilter;
using TicketStatusFilterKind = EasyRedmineTool.Core.Models.Tickets.TicketStatusFilterKind;

public interface IEasyRedmineApiClient
{
    Task<int?> GetCurrentUserIdAsync(RedmineConnection connection, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default);

    /// <summary>Projects that are in use or closed; archived ones are left out.</summary>
    Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default);

    /// <summary>Tickets of one project in every status, without those of its subprojects.</summary>
    Task<IReadOnlyList<IssueDto>> GetProjectIssuesAsync(
        RedmineConnection connection,
        int projectId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        RedmineConnection connection,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default);

    Task<IssueResponse?> GetIssueByIdAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default);

    /// <summary>Null when the ticket does not exist.</summary>
    Task<IssueDetailsDto?> GetIssueDetailsAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default);

    Task CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default);

    Task UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default);
}
