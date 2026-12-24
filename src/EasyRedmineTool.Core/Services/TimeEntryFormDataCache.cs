namespace EasyRedmineTool.Core.Services;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;

using System.Globalization;

/// <summary>Activities rarely change and booking never changes them, so they only expire by time.</summary>
internal sealed class TimeEntryFormDataCache(TimeProvider? clock = null)
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _sync = new();
    private readonly Dictionary<string, (IReadOnlyList<TimeEntryActivityDto> Items, DateTimeOffset Expires)> _activities = [];
    private readonly Dictionary<string, Lazy<Task<IReadOnlyList<TimeEntryActivityDto>>>> _activitiesInflight = [];
    private static readonly SemaphoreSlim LoadSlots = new(4, 4);

    public async Task<IReadOnlyList<TimeEntryActivityDto>> GetOrLoadActivitiesAsync(
        string cacheKey,
        Func<CancellationToken, Task<IReadOnlyList<TimeEntryActivityDto>>> loader,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Lazy<Task<IReadOnlyList<TimeEntryActivityDto>>> load;
        lock (_sync)
        {
            if (_activities.TryGetValue(cacheKey, out var cached) && _clock.GetUtcNow() < cached.Expires)
            {
                return cached.Items;
            }

            if (!_activitiesInflight.TryGetValue(cacheKey, out load!))
            {
                load = new(() => LoadActivitiesAsync(cacheKey, loader));
                _activitiesInflight.Add(cacheKey, load);
            }
        }

        // A waiter owns its cancellation; the shared operation belongs to the cache.
        return await load.Value.WaitAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<TimeEntryActivityDto>> LoadActivitiesAsync(
        string cacheKey,
        Func<CancellationToken, Task<IReadOnlyList<TimeEntryActivityDto>>> loader)
    {
        await LoadSlots.WaitAsync().ConfigureAwait(false);
        try
        {
            var loaded = await loader(CancellationToken.None);

            // Nothing can be booked without activities, so an empty answer is asked for again.
            if (loaded.Count > 0)
            {
                lock (_sync)
                {
                    _activities[cacheKey] = (loaded, _clock.GetUtcNow() + Lifetime);
                }
            }

            return loaded;
        }
        finally
        {
            lock (_sync)
            {
                _activitiesInflight.Remove(cacheKey);
            }

            LoadSlots.Release();
        }
    }

    /// <summary>Redmine manages activities per project; the ticket only matters while its project is unknown.</summary>
    public static string BuildActivitiesKey(RedmineConnection connection, int? issueId, int? projectId) =>
        projectId is { } project
            ? $"{connection.Id}|project:{project.ToString(CultureInfo.InvariantCulture)}"
            : $"{connection.Id}|issue:{issueId?.ToString(CultureInfo.InvariantCulture) ?? "-"}";
}
