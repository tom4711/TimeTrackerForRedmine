namespace EasyRedmineTool.Core.Api;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Projects;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;

using TicketAssigneeFilter = EasyRedmineTool.Core.Models.Tickets.TicketAssigneeFilter;
using TicketStatusFilterKind = EasyRedmineTool.Core.Models.Tickets.TicketStatusFilterKind;

/// <summary>
/// An in-memory Redmine with sample projects, tickets and time entries. Nothing leaves the device.
/// Bookings made in the demo live until the app is closed; each start begins with fresh sample data.
/// </summary>
public sealed class DemoRedmineApiClient : IEasyRedmineApiClient
{
    public const int DemoUserId = 1;

    private static readonly NamedEntityDto DemoUser = new() { Id = DemoUserId, Name = "Demo-Benutzer" };
    private static readonly NamedEntityDto Colleague = new() { Id = 2, Name = "Alex Beispiel" };

    private static readonly NamedEntityDto Website = new() { Id = 1, Name = "Website-Relaunch" };
    private static readonly NamedEntityDto MobileApp = new() { Id = 2, Name = "Mobile App" };
    private static readonly NamedEntityDto Internal = new() { Id = 3, Name = "Interne Organisation" };

    private static readonly IReadOnlyList<ProjectDto> Projects =
    [
        Project(Website, "website", isPublic: true, "Marketing"),
        Project(MobileApp, "mobile-app", isPublic: true, "Produkt"),
        Project(Internal, "intern", isPublic: false, "Produkt"),
    ];

    private static readonly NamedEntityDto Feature = new() { Id = 2, Name = "Feature" };
    private static readonly NamedEntityDto Bug = new() { Id = 1, Name = "Fehler" };
    private static readonly NamedEntityDto TaskTracker = new() { Id = 3, Name = "Aufgabe" };

    private static readonly NamedEntityDto Normal = new() { Id = 2, Name = "Normal" };
    private static readonly NamedEntityDto High = new() { Id = 3, Name = "Hoch" };

    private static readonly StatusDto New = new() { Id = 1, Name = "Neu" };
    private static readonly StatusDto InProgress = new() { Id = 2, Name = "In Bearbeitung" };
    private static readonly StatusDto Feedback = new() { Id = 4, Name = "Feedback" };
    private static readonly StatusDto Resolved = new() { Id = 5, Name = "Erledigt", IsClosed = true };

    private static readonly IReadOnlyList<StatusDto> Statuses = [New, InProgress, Feedback, Resolved];

    private static readonly IReadOnlyList<TimeEntryActivityDto> Activities =
    [
        new() { Id = 9, Name = "Entwicklung" },
        new() { Id = 8, Name = "Design" },
        new() { Id = 10, Name = "Besprechung" },
        new() { Id = 11, Name = "Support" },
        new() { Id = 12, Name = "Dokumentation" },
    ];

    private readonly Lock _lock = new();
    private readonly List<IssueDto> _issues;
    private readonly List<TimeEntryDto> _timeEntries;
    private readonly DateTimeOffset _createdOn;
    private int _nextTimeEntryId = 1;

    public DemoRedmineApiClient(TimeProvider clock)
        : this(clock.Today())
    {
    }

    /// <summary>Sample time entries are placed on the working days before <paramref name="today"/>.</summary>
    public DemoRedmineApiClient(DateTime today)
    {
        _createdOn = new DateTimeOffset(today.Date.AddDays(-14), TimeSpan.Zero).AddHours(9);
        var dueSoon = RedmineDates.FormatSpentOn(today.AddDays(7));
        _issues =
        [
            Issue(1041, "Startseite: neues Hero-Banner umsetzen", Website, Feature, InProgress, High, DemoUser, dueSoon),
            Issue(1042, "Kontaktformular: Pflichtfelder prüfen", Website, Bug, New, Normal, DemoUser),
            Issue(1043, "Barrierefreiheit der Navigation verbessern", Website, TaskTracker, Feedback, Normal, DemoUser),
            Issue(2017, "Push-Benachrichtigungen für Erinnerungen", MobileApp, Feature, InProgress, Normal, DemoUser),
            Issue(2018, "Absturz beim Öffnen leerer Listen", MobileApp, Bug, New, High, DemoUser),
            Issue(2019, "Dunkles Design überarbeiten", MobileApp, TaskTracker, New, Normal, null),
            Issue(3005, "Team-Besprechungen", Internal, TaskTracker, InProgress, Normal, DemoUser),
            Issue(3006, "Dokumentation der Release-Abläufe", Internal, TaskTracker, New, Normal, Colleague),
            Issue(1038, "Impressum aktualisieren", Website, TaskTracker, Resolved, Normal, DemoUser),
        ];

        _timeEntries = [];
        SeedTimeEntries(today.Date);
    }

    public Task<int?> GetCurrentUserIdAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(DemoUserId);

    public Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StatusDto>>(Statuses.Select(CloneStatus).ToList());

    public Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        Task.FromResult(Projects);

    public Task<IReadOnlyList<IssueDto>> GetProjectIssuesAsync(
        RedmineConnection connection,
        int projectId,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<IssueDto> result = _issues.Where(issue => issue.Project?.Id == projectId).Select(CloneIssue).ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<IssueDto>> GetIssuesAsync(
        RedmineConnection connection,
        TicketAssigneeFilter assigneeFilter,
        TicketStatusFilterKind statusKind,
        int? statusId = null,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<IssueDto> result = _issues
                .Where(issue => assigneeFilter switch
                {
                    TicketAssigneeFilter.Me => issue.AssignedTo?.Id == DemoUserId,
                    TicketAssigneeFilter.Unassigned => issue.AssignedTo is null,
                    _ => true,
                })
                .Where(issue => statusKind switch
                {
                    TicketStatusFilterKind.Open => issue.Status?.IsClosed != true,
                    TicketStatusFilterKind.Closed => issue.Status?.IsClosed == true,
                    TicketStatusFilterKind.Specific => statusId is null || issue.Status?.Id == statusId,
                    _ => true,
                })
                .Select(CloneIssue)
                .ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IssueResponse?> GetIssueByIdAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var issue = _issues.FirstOrDefault(i => i.Id == issueId);
            return Task.FromResult(issue is null ? null : new IssueResponse { Issue = CloneIssue(issue) });
        }
    }

    public Task<IssueDetailsDto?> GetIssueDetailsAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_issues.FirstOrDefault(i => i.Id == issueId) is not { } issue ? null : new IssueDetailsDto
            {
                Id = issue.Id,
                Subject = issue.Subject,
                Project = issue.Project,
                Tracker = issue.Tracker,
                Status = issue.Status,
                Priority = issue.Priority,
                AssignedTo = issue.AssignedTo,
                DueDate = issue.DueDate,
                Author = Colleague,
                Description = "Beispieltext der Demo. In Redmine steht hier die Beschreibung des Tickets.",
                CreatedOn = _createdOn,
                UpdatedOn = _createdOn.AddDays(3),
            });
        }
    }

    public Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
        RedmineConnection connection,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<TimeEntryDto> result = _timeEntries
                .Where(entry => RedmineDates.TryParseSpentOn(entry.SpentOn, out var day) && day >= from.Date && day <= to.Date)
                .OrderByDescending(entry => entry.SpentOn, StringComparer.Ordinal)
                .ThenByDescending(entry => entry.Id)
                .Select(CloneTimeEntry)
                .ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<IssueDto>> GetIssuesByIdsAsync(
        RedmineConnection connection,
        IReadOnlyList<int> issueIds,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyList<IssueDto> result = _issues.Where(i => issueIds.Contains(i.Id)).Select(CloneIssue).ToList();
            return Task.FromResult(result);
        }
    }

    public Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>(
            Activities.Select(a => new TimeEntryActivityDto { Id = a.Id, Name = a.Name }).ToList());

    public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
        RedmineConnection connection,
        int? issueId = null,
        int? projectId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

    public Task CreateTimeEntryAsync(
        RedmineConnection connection,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            if (Validate(request) is { } error)
            {
                return Task.FromException(error);
            }

            var entry = NewTimeEntry(request.IssueId, request.Hours, request.SpentOn, request.ActivityId, request.Comments);
            _timeEntries.Add(entry);
            return Task.CompletedTask;
        }
    }

    public Task UpdateTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        TimeEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var index = _timeEntries.FindIndex(e => e.Id == timeEntryId);
            if (index < 0)
            {
                return Task.FromException(NotFound());
            }

            if (Validate(request) is { } error)
            {
                return Task.FromException(error);
            }

            var updated = NewTimeEntry(request.IssueId, request.Hours, request.SpentOn, request.ActivityId, request.Comments, timeEntryId);
            _timeEntries[index] = updated;
            return Task.CompletedTask;
        }
    }

    public Task DeleteTimeEntryAsync(
        RedmineConnection connection,
        int timeEntryId,
        CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            var removed = _timeEntries.RemoveAll(e => e.Id == timeEntryId) > 0;
            return removed ? Task.CompletedTask : Task.FromException(NotFound());
        }
    }

    private void SeedTimeEntries(DateTime today)
    {
        // Roughly a normal working week per week: a main ticket, a meeting and some smaller work.
        (int IssueId, double Hours, int ActivityId, string Comment)[][] pattern =
        [
            [(1041, 4.5, 9, "Layout und Animation"), (3005, 1, 10, "Daily und Planung"), (1042, 2, 9, "Validierung angepasst")],
            [(2017, 5, 9, "Erinnerungen geplant"), (3005, 0.5, 10, "Daily"), (1043, 2, 8, "Fokus-Reihenfolge geprüft")],
            [(1041, 3, 9, "Responsive Varianten"), (2018, 2.5, 9, "Fehler nachgestellt"), (3005, 1.5, 10, "Sprint-Review")],
            [(2017, 6, 9, "Berechtigungsdialog"), (3005, 0.5, 10, "Daily"), (1038, 1, 12, "Texte abgestimmt")],
            [(1043, 3, 8, "Kontraste überarbeitet"), (1041, 3.5, 9, "Bilder optimiert"), (3005, 1, 10, "Retrospektive")],
        ];

        var day = today.AddDays(-1);
        var workdays = 0;
        while (workdays < 10)
        {
            if (day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
            {
                foreach (var (issueId, hours, activityId, comment) in pattern[workdays % pattern.Length])
                {
                    _timeEntries.Add(NewTimeEntry(issueId, hours, RedmineDates.FormatSpentOn(day), activityId, comment));
                }

                workdays++;
            }

            day = day.AddDays(-1);
        }

        // Today is started but not finished, so the progress bar has something to show.
        _timeEntries.Add(NewTimeEntry(3005, 0.5, RedmineDates.FormatSpentOn(today), 10, "Daily"));
        _timeEntries.Add(NewTimeEntry(1041, 2, RedmineDates.FormatSpentOn(today), 9, "Feinschliff Hero-Banner"));
    }

    private RedmineApiException? Validate(TimeEntryRequest request)
    {
        var errors = new List<LocalizedMessage>();
        if (_issues.All(i => i.Id != request.IssueId))
        {
            errors.Add(LocalizedMessage.FromKey(TextKeys.DemoValidationTicket));
        }

        if (request.Hours is <= 0 or > 24)
        {
            errors.Add(LocalizedMessage.FromKey(TextKeys.DemoValidationHours));
        }

        if (!RedmineDates.TryParseSpentOn(request.SpentOn, out _))
        {
            errors.Add(LocalizedMessage.FromKey(TextKeys.DemoValidationDate));
        }

        if (Activities.All(a => a.Id != request.ActivityId))
        {
            errors.Add(LocalizedMessage.FromKey(TextKeys.DemoValidationActivity));
        }

        return errors.Count == 0
            ? null
            : new RedmineApiException("time_entries.json")
            {
                StatusCode = 422,
                StatusText = LocalizedMessage.Literal("Unprocessable Entity"),
                Errors = errors
            };
    }

    private static RedmineApiException NotFound() => new("time_entries.json")
    {
        StatusCode = 404,
        StatusText = LocalizedMessage.Literal("Not Found")
    };

    private TimeEntryDto NewTimeEntry(int issueId, double hours, string spentOn, int activityId, string? comments, int? id = null)
    {
        var issue = _issues.First(i => i.Id == issueId);
        var activity = Activities.First(a => a.Id == activityId);
        return new TimeEntryDto
        {
            Id = id ?? _nextTimeEntryId++,
            IssueId = issueId,
            Issue = new TimeEntryIssueDto { Id = issueId, Subject = issue.Subject },
            Hours = Math.Round(hours, 2),
            SpentOn = spentOn,
            ActivityId = activityId,
            Activity = new TimeEntryActivityDto { Id = activity.Id, Name = activity.Name },
            Comments = comments ?? string.Empty,
        };
    }

    private static IssueDto Issue(
        int id,
        string subject,
        NamedEntityDto project,
        NamedEntityDto tracker,
        StatusDto status,
        NamedEntityDto priority,
        NamedEntityDto? assignee,
        string? dueDate = null) => new()
        {
            Id = id,
            Subject = subject,
            Project = project,
            Tracker = tracker,
            Status = status,
            Priority = priority,
            AssignedTo = assignee,
            DueDate = dueDate,
        };

    private static ProjectDto Project(NamedEntityDto project, string identifier, bool isPublic, string department) => new()
    {
        Id = project.Id,
        Name = project.Name,
        Identifier = identifier,
        Status = ProjectDto.StatusActive,
        IsPublic = isPublic,
        CustomFields = [new() { Id = 1, Name = "Bereich", Values = [department] }],
    };

    private static NamedEntityDto? CloneNamed(NamedEntityDto? value) =>
        value is null ? null : new NamedEntityDto { Id = value.Id, Name = value.Name };

    private static StatusDto CloneStatus(StatusDto value) => new() { Id = value.Id, Name = value.Name, IsClosed = value.IsClosed };

    private static IssueDto CloneIssue(IssueDto issue) => new()
    {
        Id = issue.Id,
        Subject = issue.Subject,
        Project = CloneNamed(issue.Project),
        Tracker = CloneNamed(issue.Tracker),
        Status = issue.Status is null ? null : CloneStatus(issue.Status),
        Priority = CloneNamed(issue.Priority),
        AssignedTo = CloneNamed(issue.AssignedTo),
        DueDate = issue.DueDate,
    };

    private static TimeEntryDto CloneTimeEntry(TimeEntryDto entry) => new()
    {
        Id = entry.Id,
        IssueId = entry.IssueId,
        Issue = entry.Issue is null ? null : new TimeEntryIssueDto { Id = entry.Issue.Id, Subject = entry.Issue.Subject, Name = entry.Issue.Name },
        Hours = entry.Hours,
        SpentOn = entry.SpentOn,
        ActivityId = entry.ActivityId,
        Activity = entry.Activity is null ? null : new TimeEntryActivityDto { Id = entry.Activity.Id, Name = entry.Activity.Name },
        Comments = entry.Comments,
    };
}
