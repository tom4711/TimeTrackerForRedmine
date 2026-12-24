namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;

/// <summary>Every request fails, so a test notices requests it did not plan for.</summary>
public class ApiClientStub : IEasyRedmineApiClient
{
    public virtual Task<HttpResponseMessage> GetCurrentUserAsync(
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<int?> GetCurrentUserIdAsync(
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        string baseUrl,
        string apiKey,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<IssueDto>> GetAllMyOpenIssuesAsync(
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IssueResponse?> GetIssueByIdAsync(
        string baseUrl,
        string apiKey,
        int issueId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        string baseUrl,
        string apiKey,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        string baseUrl,
        string apiKey,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<HttpResponseMessage> CreateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        TimeEntryCreateRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<HttpResponseMessage> UpdateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        TimeEntryUpdateRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");

    public virtual Task<HttpResponseMessage> DeleteTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This test does not expect the request.");
}
