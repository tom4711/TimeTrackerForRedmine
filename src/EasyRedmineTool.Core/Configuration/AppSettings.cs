namespace EasyRedmineTool.Core.Configuration;

using EasyRedmineTool.Core.Models.Tickets;

/// <summary>
/// Everything the app remembers. Immutable, so a snapshot can be handed out without copying it.
/// A new property also needs a field in <c>StoredSettings</c>; a test fails while it is missing there.
/// </summary>
public sealed record AppSettings
{
    public ConnectionProfile Connection { get; init; } = new();

    /// <summary>The real connection while the built-in demo is active.</summary>
    public ConnectionProfile? ParkedConnection { get; init; }

    // Shortcuts to the active connection.
    public string BaseUrl { get => Connection.BaseUrl; init => Connection = Connection with { BaseUrl = value }; }
    public string ApiKey { get => Connection.ApiKey; init => Connection = Connection with { ApiKey = value }; }
    public IReadOnlyList<int> FavoriteTicketIds { get => Connection.FavoriteTicketIds; init => Connection = Connection with { FavoriteTicketIds = value }; }
    public IReadOnlyList<int> LastLoadedTicketIds { get => Connection.LastLoadedTicketIds; init => Connection = Connection with { LastLoadedTicketIds = value }; }
    public IReadOnlyList<TimeEntryCustomFieldDefault> TimeEntryCustomFieldDefaults { get => Connection.TimeEntryCustomFieldDefaults; init => Connection = Connection with { TimeEntryCustomFieldDefaults = value }; }
    public IReadOnlyList<WorkTimerState> WorkTimers { get => Connection.WorkTimers; init => Connection = Connection with { WorkTimers = value }; }
    public TeamBoardSelection TeamBoard { get => Connection.TeamBoard; init => Connection = Connection with { TeamBoard = value }; }

    /// <summary>Tickets of the active connection.</summary>
    public IReadOnlyList<IssueDto> CachedTickets { get; init => field = [.. value ?? []]; } = [];

    public bool IsDarkMode { get; init; }

    /// <summary>The team board is optional, so the menu stays short for everyone who does not need it.</summary>
    public bool IsTeamBoardEnabled { get; init; }

    public string UiLanguage { get; init => field = value ?? string.Empty; } = string.Empty;

    public TicketAssigneeFilter TicketLoadAssigneeFilter { get; init; } = TicketAssigneeFilter.Me;
    public TicketStatusFilterKind TicketLoadStatusFilterKind { get; init; } = TicketStatusFilterKind.Open;
    public int? TicketLoadStatusId { get; init; }
    public string? TicketLoadStatusName { get; init; }
    public bool TicketLoadIncludeTimeEntryTickets { get; init; }

    public int TicketLoadTimeEntryLookbackMonths
    {
        get;
        init => field = TicketLoadFilterDefaults.NormalizeTimeEntryLookbackMonths(value);
    } = TicketLoadFilterDefaults.DefaultTimeEntryLookbackMonths;

    public double WeeklyTargetHours
    {
        get;
        init => field = WorkTargets.NormalizeWeeklyTargetHours(value);
    } = WorkTargets.DefaultWeeklyTargetHours;

    public string? DefaultActivityName
    {
        get;
        init => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public RedmineConnection GetConnection() => Connection.ToConnection();
}
