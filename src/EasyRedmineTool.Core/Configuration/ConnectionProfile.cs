namespace EasyRedmineTool.Core.Configuration;

/// <summary>A server, the key for it and what the app remembers only for this connection.</summary>
public sealed record ConnectionProfile
{
    public string BaseUrl { get; init => field = value?.Trim() ?? string.Empty; } = string.Empty;
    public string ApiKey { get; init => field = value ?? string.Empty; } = string.Empty;
    public IReadOnlyList<int> FavoriteTicketIds { get; init => field = [.. value ?? []]; } = [];
    public IReadOnlyList<int> LastLoadedTicketIds { get; init => field = [.. value ?? []]; } = [];
    public IReadOnlyList<TimeEntryCustomFieldDefault> TimeEntryCustomFieldDefaults { get; init => field = [.. value ?? []]; } = [];

    /// <summary>Running and paused work timers.</summary>
    public IReadOnlyList<WorkTimerState> WorkTimers { get; init => field = [.. value ?? []]; } = [];

    public TeamBoardSelection TeamBoard { get; init => field = value ?? new(); } = new();

    public bool IsConfigured => BaseUrl.Length > 0 || ApiKey.Length > 0;

    public RedmineConnection ToConnection() => new(BaseUrl, ApiKey);

    /// <summary>The same server and key without anything remembered for them.</summary>
    public ConnectionProfile WithoutData() => new() { BaseUrl = BaseUrl, ApiKey = ApiKey };

    // The generated text would contain the key.
    public override string ToString() => BaseUrl;
}
