namespace EasyRedmineTool.Core.Services.Interfaces;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;

public interface ITimeEntryService
{
    Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default);

    Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default);

    Task<TimeEntryOperationResult> CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default);

    Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default);

    Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default);
}
