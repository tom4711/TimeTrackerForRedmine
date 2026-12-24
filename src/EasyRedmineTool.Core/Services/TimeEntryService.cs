namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;

public class TimeEntryService(
    IEasyRedmineApiClient apiClient,
    ITicketService ticketService,
    ILogger<TimeEntryService> logger) : ITimeEntryService
{
    private readonly IEasyRedmineApiClient _apiClient = apiClient;
    private readonly ITicketService _ticketService = ticketService;
    private readonly ILogger<TimeEntryService> _logger = logger;
    private readonly TimeEntryFormDataCache _formDataCache = new();

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        _apiClient.GetRecentTimeEntryCustomFieldValuesAsync(connection, issueId, projectId, cancellationToken);

    public async Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = TimeEntryFormDataCache.BuildActivitiesKey(connection, issueId, projectId);
        return await _formDataCache.GetOrLoadActivitiesAsync(
            cacheKey,
            token => _apiClient.GetTimeEntryActivitiesAsync(connection, issueId, projectId, token),
            cancellationToken);
    }

    public async Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var entries = await _apiClient.GetAllMyTimeEntriesAsync(connection, from, to, cancellationToken);
            return new TimeEntryLoadResult { Success = true, Entries = entries };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Time entries could not be loaded ({From:yyyy-MM-dd} to {To:yyyy-MM-dd}).", from, to);
            return new TimeEntryLoadResult
            {
                Success = false,
                Localized = LocalizedMessage.FromKey(TextKeys.TimeEntriesLoadFailed, ex)
            };
        }
    }

    public Task<TimeEntryOperationResult> CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteTimeEntryMutationAsync(
            () => _apiClient.CreateTimeEntryAsync(connection, request, cancellationToken),
            request.IssueId,
            TextKeys.TimeEntriesCreated,
            TextKeys.TimeEntriesCreateFailed);

    public Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteTimeEntryMutationAsync(
            () => _apiClient.UpdateTimeEntryAsync(connection, timeEntryId, request, cancellationToken),
            request.IssueId,
            TextKeys.TimeEntriesUpdated,
            TextKeys.TimeEntriesUpdateFailed);

    public Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default) =>
        ExecuteTimeEntryMutationAsync(
            () => _apiClient.DeleteTimeEntryAsync(connection, timeEntryId, cancellationToken),
            issueId: null,
            successKey: TextKeys.TimeEntriesDeleted,
            failureKey: TextKeys.TimeEntriesDeleteFailed);

    private async Task<TimeEntryOperationResult> ExecuteTimeEntryMutationAsync(
        Func<Task> sendRequest,
        int? issueId,
        string successKey,
        string failureKey)
    {
        try
        {
            await sendRequest();
            _ticketService.InvalidateTimeEntryCache();

            return new TimeEntryOperationResult
            {
                Success = true,
                Localized = LocalizedMessage.FromKey(successKey)
            };
        }
        catch (OperationCanceledException ex)
        {
            // The request may already have been on its way.
            return UnknownOutcome(ex);
        }
        catch (RedmineApiException ex)
        {
            _logger.LogWarning(ex, "Time entry change for issue {IssueId} was not confirmed: {StatusCode}", issueId, ex.StatusCode);
            return ex.MayHaveBeenProcessed ? UnknownOutcome(ex.Reason) : Rejected(failureKey, ex.Reason);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Time entry change for issue {IssueId} could not be processed.", issueId);
            return Rejected(TextKeys.ConnectionError, ex);
        }
    }

    private static TimeEntryOperationResult Rejected(string key, object detail) => new()
    {
        Outcome = TimeEntryOutcome.Rejected,
        Localized = LocalizedMessage.FromKey(key, detail)
    };

    private TimeEntryOperationResult UnknownOutcome(object detail)
    {
        _ticketService.InvalidateTimeEntryCache();

        return new TimeEntryOperationResult
        {
            Outcome = TimeEntryOutcome.Unknown,
            Localized = LocalizedMessage.FromKey(TextKeys.TimeEntriesOutcomeUnknown, detail)
        };
    }
}
