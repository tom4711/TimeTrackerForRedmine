namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Every request succeeds without data.</summary>
public class TimeEntryServiceStub : ITimeEntryService
{
    public virtual Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([]);

    public virtual Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

    public virtual Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryLoadResult { Success = true });

    public virtual Task<TimeEntryOperationResult> CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true });

    public virtual Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true });

    public virtual Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true });
}
