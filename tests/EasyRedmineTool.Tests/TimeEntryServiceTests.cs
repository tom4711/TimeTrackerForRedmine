namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Globalization;

public class TimeEntryServiceTests
{
    [Fact]
    public async Task CreateTimeEntryAsync_invalidates_ticket_cache_on_success()
    {
        var apiClient = new FakeApiClient();
        var ticketService = new RecordingTicketService();
        var service = new TimeEntryService(apiClient, ticketService, NullLogger<TimeEntryService>.Instance);

        var result = await service.CreateTimeEntryAsync(
            TestConnection.Redmine,
            new TimeEntryRequest
            {
                IssueId = 42,
                Hours = 1,
                SpentOn = "2026-06-07",
                ActivityId = 9,
                Comments = "Test"
            });

        Assert.True(result.Success);
        Assert.Equal(1, ticketService.InvalidateCount);
    }

    [Fact]
    public async Task Create_result_follows_the_active_language()
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        var apiClient = new FakeApiClient();
        var service = new TimeEntryService(apiClient, new RecordingTicketService(), NullLogger<TimeEntryService>.Instance);
        try
        {
            UiLanguages.Use("de");
            var result = await service.CreateTimeEntryAsync(
                TestConnection.Redmine,
                new TimeEntryRequest { IssueId = 42, Hours = 1, SpentOn = "2026-06-07", ActivityId = 9 });

            Assert.Equal("Zeiteintrag wurde erstellt.", result.Message);

            UiLanguages.Use("en");
            Assert.Equal("Time entry was created.", result.Message);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public async Task Demo_validation_failure_follows_the_active_language()
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        var service = new TimeEntryService(
            new DemoRedmineApiClient(new DateTime(2026, 12, 2)),
            new RecordingTicketService(),
            NullLogger<TimeEntryService>.Instance);
        try
        {
            UiLanguages.Use("de");
            var result = await service.CreateTimeEntryAsync(
                DemoMode.Connection,
                new TimeEntryRequest
                {
                    IssueId = 999999,
                    Hours = 0,
                    SpentOn = "2026-12-02",
                    ActivityId = 9
                });

            Assert.False(result.Success);
            Assert.Contains("Ticket ist ungültig", result.Message, StringComparison.Ordinal);
            Assert.Contains("Stunden ist ungültig", result.Message, StringComparison.Ordinal);

            UiLanguages.Use("en");
            Assert.Contains("Ticket is invalid", result.Message, StringComparison.Ordinal);
            Assert.Contains("Hours are invalid", result.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("ist ungültig", result.Message, StringComparison.Ordinal);

            UiLanguages.Use("de");
            Assert.Contains("Ticket ist ungültig", result.Message, StringComparison.Ordinal);
            Assert.Contains("Stunden ist ungültig", result.Message, StringComparison.Ordinal);
        }
        finally
        {
            UiLanguages.Use("de");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public async Task CreateTimeEntryAsync_does_not_invalidate_ticket_cache_on_failure()
    {
        var apiClient = new FakeApiClient
        {
            WriteException = Rejection(422, "Unprocessable Entity", "Hours is invalid")
        };
        var ticketService = new RecordingTicketService();
        var service = new TimeEntryService(apiClient, ticketService, NullLogger<TimeEntryService>.Instance);

        var result = await service.CreateTimeEntryAsync(
            TestConnection.Redmine,
            new TimeEntryRequest
            {
                IssueId = 42,
                Hours = 1,
                SpentOn = "2026-06-07",
                ActivityId = 9
            });

        Assert.False(result.Success);
        Assert.Equal(0, ticketService.InvalidateCount);
    }

    public static TheoryData<Exception, TimeEntryOutcome> FailedWrites => new()
    {
        { new OperationCanceledException(), TimeEntryOutcome.Unknown },
        { new RedmineApiException("time_entries.json") { MayHaveBeenProcessed = true }, TimeEntryOutcome.Unknown },
        { new RedmineApiException("time_entries.json"), TimeEntryOutcome.Rejected },
        { new InvalidOperationException("bug"), TimeEntryOutcome.Rejected }
    };

    [Theory]
    [MemberData(nameof(FailedWrites))]
    public async Task Failed_writes_are_unknown_once_the_request_may_have_reached_the_server(Exception failure, TimeEntryOutcome expected)
    {
        var ticketService = new RecordingTicketService();
        var service = new TimeEntryService(
            new FakeApiClient { WriteException = failure }, ticketService, NullLogger<TimeEntryService>.Instance);

        TimeEntryOperationResult[] results =
        [
            await service.CreateTimeEntryAsync(TestConnection.Redmine, new TimeEntryRequest { IssueId = 42 }),
            await service.UpdateTimeEntryAsync(TestConnection.Redmine, 7, new TimeEntryRequest { IssueId = 42 }),
            await service.DeleteTimeEntryAsync(TestConnection.Redmine, 7)
        ];

        Assert.All(results, result => Assert.Equal(expected, result.Outcome));
        Assert.Equal(expected == TimeEntryOutcome.Unknown ? 3 : 0, ticketService.InvalidateCount);
    }

    [Fact]
    public async Task A_rejected_booking_shows_what_the_server_said()
    {
        var failure = Rejection(422, "Unprocessable Entity", "Hours is invalid", "Comment cannot be blank");
        var service = new TimeEntryService(
            new FakeApiClient { WriteException = failure }, new RecordingTicketService(), NullLogger<TimeEntryService>.Instance);

        var result = await service.CreateTimeEntryAsync(TestConnection.Redmine, new TimeEntryRequest { IssueId = 42 });

        Assert.Equal("Zeiteintrag fehlgeschlagen: Hours is invalid, Comment cannot be blank", result.Message);
    }

    [Fact]
    public async Task A_cancelled_load_is_passed_on_and_not_logged()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var logger = new CountingLogger();
        var service = new TimeEntryService(
            new FakeApiClient { GetTimeEntriesException = new OperationCanceledException(cancelled.Token) }, new RecordingTicketService(), logger);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.GetMyTimeEntriesAsync(TestConnection.Redmine, DateTime.Today, DateTime.Today, cancelled.Token));

        Assert.Equal(0, logger.Count);
    }

    [Fact]
    public async Task A_cancelled_booking_is_unknown_but_no_error()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var logger = new CountingLogger();
        var service = new TimeEntryService(
            new FakeApiClient { WriteException = new OperationCanceledException(cancelled.Token) }, new RecordingTicketService(), logger);

        var result = await service.CreateTimeEntryAsync(TestConnection.Redmine, new TimeEntryRequest { IssueId = 42 }, cancelled.Token);

        Assert.Equal(TimeEntryOutcome.Unknown, result.Outcome);
        Assert.Equal(0, logger.Count);
    }

    [Fact]
    public async Task UpdateTimeEntryAsync_invalidates_ticket_cache_on_success()
    {
        var apiClient = new FakeApiClient();
        var ticketService = new RecordingTicketService();
        var service = new TimeEntryService(apiClient, ticketService, NullLogger<TimeEntryService>.Instance);

        var result = await service.UpdateTimeEntryAsync(
            TestConnection.Redmine,
            7,
            new TimeEntryRequest
            {
                IssueId = 42,
                Hours = 2,
                SpentOn = "2026-06-07",
                ActivityId = 9
            });

        Assert.True(result.Success);
        Assert.Equal(1, ticketService.InvalidateCount);
    }

    [Fact]
    public async Task DeleteTimeEntryAsync_invalidates_ticket_cache_on_success()
    {
        var apiClient = new FakeApiClient();
        var ticketService = new RecordingTicketService();
        var service = new TimeEntryService(apiClient, ticketService, NullLogger<TimeEntryService>.Instance);

        var result = await service.DeleteTimeEntryAsync(TestConnection.Redmine, 7);

        Assert.True(result.Success);
        Assert.Equal(1, ticketService.InvalidateCount);
    }

    [Fact]
    public async Task GetMyTimeEntriesAsync_returns_failure_result_on_exception()
    {
        var apiClient = new FakeApiClient
        {
            GetTimeEntriesException = new HttpRequestException("network down")
        };
        var service = new TimeEntryService(apiClient, new RecordingTicketService(), NullLogger<TimeEntryService>.Instance);

        var result = await service.GetMyTimeEntriesAsync(
            TestConnection.Redmine,
            DateTime.Today,
            DateTime.Today);

        Assert.False(result.Success);
        Assert.Contains("network down", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetActivitiesAsync_does_not_disguise_a_network_error_as_an_empty_list()
    {
        var apiClient = new FakeApiClient { ActivitiesException = new HttpRequestException("network down") };
        var service = new TimeEntryService(apiClient, new RecordingTicketService(), NullLogger<TimeEntryService>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() => service.GetActivitiesAsync(TestConnection.Redmine, issueId: 1));
    }

    [Fact]
    public async Task Activities_are_loaded_once_per_project_and_survive_a_booking()
    {
        var apiClient = new FakeApiClient
        {
            Activities = [new() { Id = 9, Name = "Dev" }]
        };
        var service = new TimeEntryService(apiClient, new RecordingTicketService(), NullLogger<TimeEntryService>.Instance);

        await service.GetActivitiesAsync(TestConnection.Redmine, issueId: 1, projectId: 5);
        await service.CreateTimeEntryAsync(TestConnection.Redmine, new TimeEntryRequest { IssueId = 1 });
        await service.GetActivitiesAsync(TestConnection.Redmine, issueId: 2, projectId: 5);
        Assert.Equal(1, apiClient.ActivityLoadCount);

        await service.GetActivitiesAsync(TestConnection.Redmine, issueId: 3, projectId: 6);
        Assert.Equal(2, apiClient.ActivityLoadCount);
    }

    [Fact]
    public async Task GetActivitiesAsync_caches_per_issue_and_project()
    {
        var apiClient = new FakeApiClient();
        var service = new TimeEntryService(apiClient, new RecordingTicketService(), NullLogger<TimeEntryService>.Instance);

        await service.GetActivitiesAsync(TestConnection.Redmine, issueId: 1, projectId: 5);
        await service.GetActivitiesAsync(TestConnection.Redmine, issueId: 1, projectId: 5);
        await service.GetActivitiesAsync(TestConnection.Redmine, issueId: 2, projectId: 9);

        Assert.Equal(2, apiClient.ActivityLoadCount);
    }

    private static RedmineApiException Rejection(int statusCode, string statusText, params string[] errors) => new("time_entries.json")
    {
        StatusCode = statusCode,
        StatusText = LocalizedMessage.Literal(statusText),
        Errors = [.. errors.Select(LocalizedMessage.Literal)]
    };

    private sealed class CountingLogger : ILogger<TimeEntryService>
    {
        public int Count { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Count++;
    }

    private sealed class FakeApiClient : ApiClientStub
    {
        public Exception? GetTimeEntriesException { get; set; }
        public Exception? WriteException { get; set; }
        public Exception? ActivitiesException { get; set; }
        public IReadOnlyList<TimeEntryActivityDto> Activities { get; set; } = [new() { Id = 1, Name = "Default" }];
        public int ActivityLoadCount { get; private set; }

        public override Task<IReadOnlyList<TimeEntryDto>> GetAllMyTimeEntriesAsync(
            RedmineConnection connection,
            DateTime from,
            DateTime to,
            CancellationToken cancellationToken = default)
        {
            if (GetTimeEntriesException is not null)
            {
                throw GetTimeEntriesException;
            }

            return Task.FromResult<IReadOnlyList<TimeEntryDto>>([]);
        }

        public override Task<IReadOnlyList<TimeEntryActivityDto>> GetTimeEntryActivitiesAsync(
            RedmineConnection connection,
            int? issueId = null,
            int? projectId = null,
            CancellationToken cancellationToken = default)
        {
            ActivityLoadCount++;
            if (ActivitiesException is not null) return Task.FromException<IReadOnlyList<TimeEntryActivityDto>>(ActivitiesException);
            return Task.FromResult(Activities);
        }

        public override Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentTimeEntryCustomFieldValuesAsync(
            RedmineConnection connection,
            int? issueId = null,
            int? projectId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

        public override Task CreateTimeEntryAsync(
            RedmineConnection connection,
            TimeEntryRequest request,
            CancellationToken cancellationToken = default) =>
            WriteException is null ? Task.CompletedTask : Task.FromException(WriteException);

        public override Task UpdateTimeEntryAsync(
            RedmineConnection connection,
            int timeEntryId,
            TimeEntryRequest request,
            CancellationToken cancellationToken = default) =>
            WriteException is null ? Task.CompletedTask : Task.FromException(WriteException);

        public override Task DeleteTimeEntryAsync(
            RedmineConnection connection,
            int timeEntryId,
            CancellationToken cancellationToken = default) =>
            WriteException is null ? Task.CompletedTask : Task.FromException(WriteException);
    }

    internal sealed class RecordingTicketService : TicketServiceStub
    {
        public int InvalidateCount { get; private set; }

        public override void InvalidateTimeEntryCache() => InvalidateCount++;
    }
}
