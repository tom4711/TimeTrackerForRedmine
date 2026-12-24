namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;

public class TicketServiceCacheTests
{
    [Fact]
    public async Task InvalidateTimeEntryCache_forces_fresh_time_entry_load()
    {
        var apiClient = new CountingTimeEntryApiClient();
        var service = new TicketService(apiClient);

        var filter = new TicketLoadFilter { OnlyTimeEntryTickets = true };
        await service.GetTicketsForListAsync(TestConnection.Redmine, filter);
        await service.GetTicketsForListAsync(TestConnection.Redmine, filter);
        service.InvalidateTimeEntryCache();
        await service.GetTicketsForListAsync(TestConnection.Redmine, filter);

        Assert.Equal(2, apiClient.TimeEntryRequestCount);
    }

    [Fact]
    public async Task GetTicketsForListAsync_without_time_entries_does_not_query_time_entries()
    {
        var apiClient = new CountingTimeEntryApiClient();
        var service = new TicketService(apiClient);

        await service.GetTicketsForListAsync(
            TestConnection.Redmine,
            new TicketLoadFilter { OnlyTimeEntryTickets = false });

        Assert.Equal(0, apiClient.TimeEntryRequestCount);
    }

    [Fact]
    public async Task Invalidation_during_load_prevents_old_cache_publication_and_sharing()
    {
        var oldGate = new TaskCompletionSource<IReadOnlyList<TimeEntryDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var freshGate = new TaskCompletionSource<IReadOnlyList<TimeEntryDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var api = new CountingTimeEntryApiClient { Load = count => count == 1 ? oldGate.Task : freshGate.Task };
        var service = new TicketService(api);
        var filter = new TicketLoadFilter { OnlyTimeEntryTickets = true };
        var oldLoad = service.GetTicketsForListAsync(TestConnection.Redmine, filter);
        service.InvalidateTimeEntryCache();
        var newLoad = service.GetTicketsForListAsync(TestConnection.Redmine, filter);
        oldGate.SetResult([new() { Issue_Id = 1 }]);
        await oldLoad;
        var otherNewReader = service.GetTicketsForListAsync(TestConnection.Redmine, filter);
        freshGate.SetResult([new() { Issue_Id = 2 }]);
        Assert.Equal(2, (await newLoad).Tickets[0].Id);
        Assert.Equal(2, (await otherNewReader).Tickets[0].Id);
        Assert.Equal(2, (await service.GetTicketsForListAsync(TestConnection.Redmine, filter)).Tickets[0].Id);
        Assert.Equal(2, api.TimeEntryRequestCount);
    }

    [Fact]
    public async Task Concurrent_readers_share_load_and_waiter_cancellation_is_independent()
    {
        var gate = new TaskCompletionSource<IReadOnlyList<TimeEntryDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var api = new CountingTimeEntryApiClient { Load = _ => gate.Task };
        var service = new TicketService(api);
        var filter = new TicketLoadFilter { OnlyTimeEntryTickets = true };
        using var cancellation = new CancellationTokenSource();
        var first = service.GetTicketsForListAsync(TestConnection.Redmine, filter, cancellation.Token);
        var second = service.GetTicketsForListAsync(TestConnection.Redmine, filter);
        cancellation.Cancel();
        gate.SetResult([]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await second;
        Assert.Equal(1, api.TimeEntryRequestCount);
    }

    private sealed class CountingTimeEntryApiClient : ApiClientStub
    {
        public int TimeEntryRequestCount { get; private set; }
        public Func<int, Task<IReadOnlyList<TimeEntryDto>>>? Load { get; init; }

        public override Task<int?> GetCurrentUserIdAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult<int?>(1);

        public override Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(
            RedmineConnection connection,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StatusDto>>([]);

        public override Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
            RedmineConnection connection,
            TicketAssigneeFilter assigneeFilter,
            TicketStatusFilterKind statusKind,
            int? statusId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IssueDto>>([]);

        public override Task<IReadOnlyList<IssueDto>> GetAllMyOpenIssuesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IssueDto>>([]);

        public override Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
            RedmineConnection connection,
            DateTime from,
            DateTime to,
            CancellationToken cancellationToken = default)
        {
            TimeEntryRequestCount++;
            return Load?.Invoke(TimeEntryRequestCount) ?? Task.FromResult<IReadOnlyList<TimeEntryDto>>([]);
        }

        public override Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
            RedmineConnection connection,
            IReadOnlyList<int> issueIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IssueDto>>(issueIds.Select(id => new IssueDto { Id = id }).ToList());
    }
}
