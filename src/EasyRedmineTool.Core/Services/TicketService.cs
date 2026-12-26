namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.Concurrent;
using System.Net;

public class TicketService(IEasyRedmineApiClient apiClient, TimeProvider? clock = null) : ITicketService
{
    public const int DefaultTimeEntryLookbackMonths = TicketLoadFilterDefaults.DefaultTimeEntryLookbackMonths;
    private const int MaxConcurrentProjects = 4;
    private static readonly TimeSpan TimeEntryCacheTtl = TimeSpan.FromMinutes(5);

    public static int NormalizeTimeEntryLookbackMonths(int months) =>
        TicketLoadFilterDefaults.NormalizeTimeEntryLookbackMonths(months);

    private readonly IEasyRedmineApiClient _apiClient = apiClient;
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _timeEntryCacheLock = new();
    private long _timeEntryCacheGeneration;
    private readonly Dictionary<string, Lazy<Task<IReadOnlyList<TimeEntryDto>>>> _timeEntryInflight = new();
    private string? _timeEntryCacheKey;
    private DateTimeOffset _timeEntryCacheExpiresAt;
    private IReadOnlyList<TimeEntryDto> _cachedTimeEntries = [];

    public void InvalidateTimeEntryCache()
    {
        lock (_timeEntryCacheLock)
        {
            _timeEntryCacheGeneration++;
            _timeEntryInflight.Clear();
            _timeEntryCacheKey = null;
            _timeEntryCacheExpiresAt = DateTimeOffset.MinValue;
            _cachedTimeEntries = [];
        }
    }

    public async Task<TicketListLoadResult> GetTicketsForListAsync(
        RedmineConnection connection,
        TicketLoadFilter filter,
        CancellationToken cancellationToken = default)
    {
        if (!filter.OnlyTimeEntryTickets)
        {
            var primaryIssues = await _apiClient.GetIssuesAsync(
                connection,
                filter.Assignee,
                filter.StatusKind,
                filter.StatusId,
                cancellationToken);
            var primaryOnly = primaryIssues.OrderBy(ticket => ticket.Id).ToList();
            return new TicketListLoadResult { Tickets = primaryOnly };
        }

        var to = _clock.Today();
        var from = GetTimeEntryFetchFrom(to, filter.TimeEntryLookbackMonths);
        var timeEntries = await GetTimeEntriesWithCacheAsync(connection, from, to, cancellationToken);

        var issueIds = timeEntries
            .Select(entry => entry.GetIssueId())
            .Where(id => id > 0)
            .Distinct()
            .ToList();

        List<IssueDto> tickets = issueIds.Count == 0
            ? []
            : (await _apiClient.GetIssuesByIdsAsync(connection, issueIds, cancellationToken)).ToList();

        var lastTimeEntryByIssue = BuildLastTimeEntryLookup(timeEntries);

        tickets = tickets
            .OrderBy(ticket => ticket.Id)
            .Select(ticket => lastTimeEntryByIssue.TryGetValue(ticket.Id, out var lastEntry) ? ticket with { LastTimeEntryOn = lastEntry } : ticket)
            .ToList();

        return new TicketListLoadResult
        {
            Tickets = tickets,
            MissingTicketCount = issueIds.Count - tickets.Count
        };
    }

    public async Task<IssueDto?> GetIssueByIdAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default)
    {
        var result = await _apiClient.GetIssueByIdAsync(connection, issueId, cancellationToken);
        return result?.Issue;
    }

    public Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        _apiClient.GetIssueStatusesAsync(connection, cancellationToken);

    public Task<IssueDetailsDto?> GetIssueDetailsAsync(
        RedmineConnection connection,
        int issueId,
        CancellationToken cancellationToken = default) =>
        _apiClient.GetIssueDetailsAsync(connection, issueId, cancellationToken);

    public Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default) =>
        _apiClient.GetIssuesByIdsAsync(connection, issueIds, cancellationToken);

    public Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(
        RedmineConnection connection,
        CancellationToken cancellationToken = default) =>
        _apiClient.GetProjectsAsync(connection, cancellationToken);

    public async Task<IReadOnlyDictionary<int, IReadOnlyList<IssueDto>>> GetTicketsByProjectAsync(
        RedmineConnection connection,
        IReadOnlyList<int> projectIds,
        CancellationToken cancellationToken = default)
    {
        var result = new ConcurrentDictionary<int, IReadOnlyList<IssueDto>>();
        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentProjects, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(projectIds.Distinct(), options, async (projectId, token) =>
        {
            try
            {
                var tickets = await _apiClient.GetProjectIssuesAsync(connection, projectId, token);
                // Servers that do not know the subproject filter also send tickets of subprojects.
                result[projectId] = tickets.Where(ticket => ticket.Project is null || ticket.Project.Id == projectId).ToList();
            }
            catch (RedmineApiException ex) when (ex.StatusCode is (int)HttpStatusCode.Forbidden or (int)HttpStatusCode.NotFound)
            {
                // For example a project without ticket tracking; the caller sees that it is missing.
            }
        });
        return result;
    }

    internal static DateTime GetTimeEntryFetchFrom(DateTime to, int lookbackMonths) =>
        to.AddMonths(-NormalizeTimeEntryLookbackMonths(lookbackMonths));

    internal static Dictionary<int, DateTime> BuildLastTimeEntryLookup(IReadOnlyList<TimeEntryDto> timeEntries)
    {
        return timeEntries
            .Select(entry => new
            {
                IssueId = entry.GetIssueId(),
                SpentOn = RedmineDates.TryParseSpentOn(entry.SpentOn)
            })
            .Where(x => x.IssueId > 0 && x.SpentOn.HasValue)
            .GroupBy(x => x.IssueId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.SpentOn!.Value));
    }

    private async Task<IReadOnlyList<TimeEntryDto>> GetTimeEntriesWithCacheAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cacheKey = $"{connection.Id}|{RedmineDates.FormatSpentOn(from)}|{RedmineDates.FormatSpentOn(to)}";
        Lazy<Task<IReadOnlyList<TimeEntryDto>>> load;
        lock (_timeEntryCacheLock)
        {
            if (_timeEntryCacheKey == cacheKey && _clock.GetUtcNow() < _timeEntryCacheExpiresAt)
            {
                return _cachedTimeEntries;
            }

            if (!_timeEntryInflight.TryGetValue(cacheKey, out load!))
            {
                var generation = _timeEntryCacheGeneration;
                load = new(() => LoadTimeEntriesAsync(cacheKey, generation, connection, from, to));
                _timeEntryInflight.Add(cacheKey, load);
            }
        }

        return await load.Value.WaitAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<TimeEntryDto>> LoadTimeEntriesAsync(
        string cacheKey,
        long generation,
        RedmineConnection connection,
        DateTime from,
        DateTime to)
    {
        try
        {
            var entries = await _apiClient.GetAllMyTimeEntriesAsync(connection, from, to, CancellationToken.None);
            lock (_timeEntryCacheLock)
            {
                if (_timeEntryCacheGeneration == generation)
                {
                    _timeEntryCacheKey = cacheKey;
                    _timeEntryCacheExpiresAt = _clock.GetUtcNow().Add(TimeEntryCacheTtl);
                    _cachedTimeEntries = entries;
                }
            }

            return entries;
        }
        finally
        {
            lock (_timeEntryCacheLock)
            {
                if (_timeEntryCacheGeneration == generation)
                {
                    _timeEntryInflight.Remove(cacheKey);
                }
            }
        }
    }
}
