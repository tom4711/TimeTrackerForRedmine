namespace EasyRedmineTool.Testing;

using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

/// <summary>Every request succeeds without data.</summary>
public class TimeEntryServiceStub : ITimeEntryService
{
    public virtual Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([]);

    public virtual Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
        string baseUrl,
        string apiKey,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

    public virtual Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
        string baseUrl,
        string apiKey,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryLoadResult { Success = true });

    public virtual Task<TimeEntryOperationResult> CreateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        TimeEntryCreateRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true });

    public virtual Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        TimeEntryUpdateRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true });

    public virtual Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
        string baseUrl,
        string apiKey,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true });
}
