namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;

public class TimeEntryFormDataCacheTests
{
    [Fact]
    public async Task GetOrLoadActivitiesAsync_completes_shared_load_even_when_first_caller_is_cancelled()
    {
        var cache = new TimeEntryFormDataCache();
        var loadCount = 0;
        var gate = new TaskCompletionSource();

        Task<IReadOnlyList<TimeEntryActivityDto>> Loader(CancellationToken cancellationToken)
        {
            loadCount++;
            return WaitForGateAsync(gate);
        }

        using var cancelled = new CancellationTokenSource();
        var firstLoad = cache.GetOrLoadActivitiesAsync("activities", Loader, cancelled.Token);
        var secondLoad = cache.GetOrLoadActivitiesAsync("activities", Loader, CancellationToken.None);

        cancelled.Cancel();
        gate.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstLoad);
        var activities = await secondLoad;

        Assert.Equal(1, loadCount);
        Assert.Single(activities);
        Assert.Equal("Dev", activities[0].Name);
    }

    [Fact]
    public async Task Activities_are_loaded_again_after_their_lifetime()
    {
        var clock = new ManualClock();
        var cache = new TimeEntryFormDataCache(clock);
        var loads = 0;
        Task<IReadOnlyList<TimeEntryActivityDto>> Loader(CancellationToken _) =>
            Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([new() { Id = ++loads }]);

        await cache.GetOrLoadActivitiesAsync("key", Loader, default);
        clock.Now += TimeEntryFormDataCache.Lifetime - TimeSpan.FromSeconds(1);
        Assert.Equal(1, (await cache.GetOrLoadActivitiesAsync("key", Loader, default))[0].Id);
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Equal(2, (await cache.GetOrLoadActivitiesAsync("key", Loader, default))[0].Id);
    }

    [Fact]
    public async Task An_empty_answer_and_a_failure_are_not_remembered()
    {
        var cache = new TimeEntryFormDataCache();
        var loads = 0;
        Task<IReadOnlyList<TimeEntryActivityDto>> Loader(CancellationToken _) => ++loads switch
        {
            1 => Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([]),
            2 => Task.FromException<IReadOnlyList<TimeEntryActivityDto>>(new HttpRequestException()),
            _ => Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([new() { Id = 3 }])
        };

        Assert.Empty(await cache.GetOrLoadActivitiesAsync("key", Loader, default));
        await Assert.ThrowsAsync<HttpRequestException>(() => cache.GetOrLoadActivitiesAsync("key", Loader, default));
        Assert.Equal(3, Assert.Single(await cache.GetOrLoadActivitiesAsync("key", Loader, default)).Id);
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static async Task<IReadOnlyList<TimeEntryActivityDto>> WaitForGateAsync(
        TaskCompletionSource gate)
    {
        await gate.Task;
        return [new TimeEntryActivityDto { Id = 1, Name = "Dev" }];
    }
}
