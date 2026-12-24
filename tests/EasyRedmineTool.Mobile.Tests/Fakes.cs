namespace EasyRedmineTool.Mobile.Tests;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Mobile.ViewModels;
using EasyRedmineTool.Testing;

internal sealed class FakeConnectionTest : IConnectionTestService
{
    public Task<ConnectionTestResult> TestConnectionAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ConnectionTestResult(true, LocalizedMessage.Literal("Verbindung erfolgreich.")));
}

internal sealed class FakeTickets(IReadOnlyList<IssueDto> tickets) : TicketServiceStub
{
    public override Task<IReadOnlyList<IssueDto>> GetMyOpenIssuesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) => Task.FromResult(tickets);
    public override Task<TicketListLoadResult> GetTicketsForListAsync(RedmineConnection connection, TicketLoadFilter filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TicketListLoadResult { Tickets = tickets, OpenTicketCount = tickets.Count });
    public override Task<IssueDto?> GetIssueByIdAsync(RedmineConnection connection, int issueId, CancellationToken cancellationToken = default) =>
        Task.FromResult(tickets.FirstOrDefault(ticket => ticket.Id == issueId));
    public override Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StatusDto>>([new() { Id = 1, Name = "Neu" }, new() { Id = 2, Name = "In Bearbeitung" }]);
}

internal sealed class FakeTimeEntries : TimeEntryServiceStub
{
    public List<TimeEntryDto> Today { get; } = [];
    public List<TimeEntryRequest> Created { get; } = [];
    public List<int?> ActivityRequests { get; } = [];

    public override Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(RedmineConnection connection, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default)
    {
        ActivityRequests.Add(issueId);
        return Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([new() { Id = 9, Name = "Entwicklung" }, new() { Id = 10, Name = "Besprechung" }]);
    }

    public override Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(RedmineConnection connection, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryLoadResult { Success = true, Entries = [.. Today] });

    public override Task<TimeEntryOperationResult> CreateTimeEntryAsync(RedmineConnection connection, TimeEntryRequest request, CancellationToken cancellationToken = default)
    {
        Created.Add(request);
        Today.Add(new TimeEntryDto
        {
            Id = 1000 + Created.Count, Issue_Id = request.IssueId, Hours = request.Hours, Spent_On = request.SpentOn,
            Activity_Id = request.ActivityId, Activity = new() { Id = request.ActivityId, Name = "Entwicklung" }, Comments = request.Comments
        });
        return Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "Zeit gebucht." });
    }

    public override Task<TimeEntryOperationResult> UpdateTimeEntryAsync(RedmineConnection connection, int timeEntryId, TimeEntryRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "Gespeichert." });

    public override Task<TimeEntryOperationResult> DeleteTimeEntryAsync(RedmineConnection connection, int timeEntryId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "Gelöscht." });
}

internal static class ShellFactory
{
    public static List<IssueDto> SampleTickets() =>
    [
        new() { Id = 4711, Subject = "Kundenportal: Login über SSO", Project = new() { Id = 1, Name = "Kundenportal" }, Status = new() { Id = 2, Name = "In Bearbeitung" }, LastTimeEntryOn = DateTime.Today.AddDays(-1) },
        new() { Id = 4802, Subject = "Wöchentliches Team-Meeting", Project = new() { Id = 2, Name = "Intern" }, Status = new() { Id = 1, Name = "Neu" }, LastTimeEntryOn = DateTime.Today.AddDays(-3) },
        new() { Id = 4920, Subject = "Fehler beim CSV-Export großer Rechnungen", Project = new() { Id = 3, Name = "Abrechnung" }, Status = new() { Id = 1, Name = "Neu" } },
        new() { Id = 5013, Subject = "Code-Review Release 2.4", Project = new() { Id = 1, Name = "Kundenportal" }, Status = new() { Id = 2, Name = "In Bearbeitung" } },
    ];

    public static (MobileShellViewModel Shell, FakeTimeEntries TimeEntries, MemorySettings Settings) Create(bool configured = true, bool withFavorites = true, WorkTimerState? timer = null)
    {
        var tickets = SampleTickets();
        var settings = new MemorySettings(new AppSettings
        {
            BaseUrl = "https://redmine.example.com",
            ApiKey = configured ? "fake-key" : string.Empty,
            CachedTickets = configured ? tickets : [],
            FavoriteTicketIds = configured && withFavorites ? [4711, 4802, 5013] : [],
            WeeklyTargetHours = 40,
            WorkTimers = timer is null ? [] : [timer]
        }) { IsApiKeyStoredSecurely = true };
        var timeEntries = new FakeTimeEntries();
        var shell = new MobileShellViewModel(
            new SettingsViewModel(new FakeConnectionTest(), settings, timeEntries),
            new TicketListViewModel(new FakeTickets(tickets), settings, new RecordingLinkOpener()),
            new TimeEntriesViewModel(settings, timeEntries, new RecordingLinkOpener()),
            new WeekOverviewViewModel(settings, timeEntries),
            new RecentWeeksViewModel(settings, timeEntries),
            settings);
        return (shell, timeEntries, settings);
    }
}
