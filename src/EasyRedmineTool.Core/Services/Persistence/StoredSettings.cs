namespace EasyRedmineTool.Core.Services.Persistence;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Tickets;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// The settings as they are written to the file. Files of older versions must stay readable, so the names are fixed.
/// </summary>
internal sealed class StoredSettings
{
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string? SuspendedBaseUrl { get; set; }
    public string? SuspendedApiKey { get; set; }
    public List<int>? SuspendedFavoriteTicketIds { get; set; }
    public List<int>? SuspendedLastLoadedTicketIds { get; set; }
    public List<TimeEntryCustomFieldDefault>? SuspendedTimeEntryCustomFieldDefaults { get; set; }
    public List<WorkTimerState>? SuspendedWorkTimers { get; set; }
    public TeamBoardSelection? SuspendedTeamBoard { get; set; }
    public bool IsDarkMode { get; set; }
    public bool IsTeamBoardEnabled { get; set; }
    public string? UiLanguage { get; set; }

    /// <summary>Only used by schema 1; later versions keep the tickets in a file of their own.</summary>
    public List<IssueDto>? CachedTickets { get; set; }

    public List<int>? FavoriteTicketIds { get; set; }
    public List<int>? LastLoadedTicketIds { get; set; }
    public TicketAssigneeFilter TicketLoadAssigneeFilter { get; set; } = TicketAssigneeFilter.Me;
    public TicketStatusFilterKind TicketLoadStatusFilterKind { get; set; } = TicketStatusFilterKind.Open;
    public int? TicketLoadStatusId { get; set; }
    public string? TicketLoadStatusName { get; set; }
    public bool TicketLoadIncludeTimeEntryTickets { get; set; }
    public int TicketLoadTimeEntryLookbackMonths { get; set; } = TicketLoadFilterDefaults.DefaultTimeEntryLookbackMonths;
    public List<TimeEntryCustomFieldDefault>? TimeEntryCustomFieldDefaults { get; set; }
    public double WeeklyTargetHours { get; set; } = WorkTargets.DefaultWeeklyTargetHours;
    public string? DefaultActivityName { get; set; }
    public List<WorkTimerState>? WorkTimers { get; set; }
    public TeamBoardSelection? TeamBoard { get; set; }

    public static StoredSettings From(AppSettings settings) => new()
    {
        BaseUrl = settings.Connection.BaseUrl,
        ApiKey = settings.Connection.ApiKey,
        FavoriteTicketIds = [.. settings.Connection.FavoriteTicketIds],
        LastLoadedTicketIds = [.. settings.Connection.LastLoadedTicketIds],
        TimeEntryCustomFieldDefaults = [.. settings.Connection.TimeEntryCustomFieldDefaults],
        WorkTimers = [.. settings.Connection.WorkTimers],
        TeamBoard = settings.Connection.TeamBoard,
        SuspendedBaseUrl = settings.ParkedConnection?.BaseUrl ?? string.Empty,
        SuspendedApiKey = settings.ParkedConnection?.ApiKey ?? string.Empty,
        SuspendedFavoriteTicketIds = [.. settings.ParkedConnection?.FavoriteTicketIds ?? []],
        SuspendedLastLoadedTicketIds = [.. settings.ParkedConnection?.LastLoadedTicketIds ?? []],
        SuspendedTimeEntryCustomFieldDefaults = [.. settings.ParkedConnection?.TimeEntryCustomFieldDefaults ?? []],
        SuspendedWorkTimers = [.. settings.ParkedConnection?.WorkTimers ?? []],
        SuspendedTeamBoard = settings.ParkedConnection?.TeamBoard,
        CachedTickets = [],
        IsDarkMode = settings.IsDarkMode,
        IsTeamBoardEnabled = settings.IsTeamBoardEnabled,
        UiLanguage = settings.UiLanguage,
        TicketLoadAssigneeFilter = settings.TicketLoadAssigneeFilter,
        TicketLoadStatusFilterKind = settings.TicketLoadStatusFilterKind,
        TicketLoadStatusId = settings.TicketLoadStatusId,
        TicketLoadStatusName = settings.TicketLoadStatusName,
        TicketLoadIncludeTimeEntryTickets = settings.TicketLoadIncludeTimeEntryTickets,
        TicketLoadTimeEntryLookbackMonths = settings.TicketLoadTimeEntryLookbackMonths,
        WeeklyTargetHours = settings.WeeklyTargetHours,
        DefaultActivityName = settings.DefaultActivityName
    };

    public AppSettings ToSettings()
    {
        RejectGaps(CachedTickets, TimeEntryCustomFieldDefaults, SuspendedTimeEntryCustomFieldDefaults, WorkTimers, SuspendedWorkTimers);
        var parked = new ConnectionProfile
        {
            BaseUrl = SuspendedBaseUrl!,
            ApiKey = SuspendedApiKey!,
            FavoriteTicketIds = SuspendedFavoriteTicketIds!,
            LastLoadedTicketIds = SuspendedLastLoadedTicketIds!,
            TimeEntryCustomFieldDefaults = SuspendedTimeEntryCustomFieldDefaults!,
            WorkTimers = SuspendedWorkTimers!,
            TeamBoard = SuspendedTeamBoard!
        };
        return new()
        {
            Connection = new()
            {
                BaseUrl = BaseUrl!,
                ApiKey = ApiKey!,
                FavoriteTicketIds = FavoriteTicketIds!,
                LastLoadedTicketIds = LastLoadedTicketIds!,
                TimeEntryCustomFieldDefaults = TimeEntryCustomFieldDefaults!,
                WorkTimers = WorkTimers!,
                TeamBoard = TeamBoard!
            },
            ParkedConnection = parked.IsConfigured ? parked : null,
            CachedTickets = CachedTickets!,
            IsDarkMode = IsDarkMode,
            IsTeamBoardEnabled = IsTeamBoardEnabled,
            UiLanguage = UiLanguage!,
            TicketLoadAssigneeFilter = TicketLoadAssigneeFilter,
            TicketLoadStatusFilterKind = TicketLoadStatusFilterKind,
            TicketLoadStatusId = TicketLoadStatusId,
            TicketLoadStatusName = TicketLoadStatusName,
            TicketLoadIncludeTimeEntryTickets = TicketLoadIncludeTimeEntryTickets,
            TicketLoadTimeEntryLookbackMonths = TicketLoadTimeEntryLookbackMonths,
            WeeklyTargetHours = WeeklyTargetHours,
            DefaultActivityName = DefaultActivityName
        };
    }

    private static void RejectGaps(params IEnumerable<object?>?[] lists)
    {
        if (lists.Any(list => list?.Contains(null) == true)) throw new JsonException("Invalid settings collection.");
    }
}

internal sealed class SettingsDocument
{
    public const int CurrentSchema = 3;

    public int SchemaVersion { get; set; } = 1;
    public string? ConnectionIdentity { get; set; }
    public string? TicketCacheRevision { get; set; }
    public Dictionary<string, TicketRevisionHistory>? TicketCacheHistory { get; set; }
    public StoredSettings? AppSettings { get; set; }

    public static SettingsDocument Parse(string json)
    {
        var document = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.SettingsDocument);
        return document is { AppSettings: not null, SchemaVersion: >= 1 and <= CurrentSchema }
            ? document
            : throw new JsonException("Invalid settings document.");
    }
}

internal sealed class TicketDocument
{
    public string? ConnectionIdentity { get; set; }
    public string? TicketCacheRevision { get; set; }
    public List<IssueDto>? CachedTickets { get; set; }
}

internal sealed record TicketRevisionHistory(string Current, string? Previous);

/// <summary>Source-generated metadata keeps settings persistence working under trimming and AOT (iOS).</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SettingsDocument))]
[JsonSerializable(typeof(TicketDocument))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
