namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.SeriesBooking;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Testing;

public class SeriesBookingServiceTests
{
    private static readonly DateTime[] Dates = [new(2026, 6, 1), new(2026, 6, 2), new(2026, 6, 3)];

    private readonly AnsweringService _timeEntries = new();
    private readonly List<string> _progress = [];

    private Task<SeriesBookingResult> BookAsync(CancellationToken stop = default) =>
        new SeriesBookingService(_timeEntries).BookAsync(
            new RedmineConnection("https://redmine.example/", "key"),
            new SeriesBookingRequest(
                new() { Id = 42 }, ActivityId: 9, Hours: 1.5, "Daily",
                [new() { Id = 5, Name = "Team", Value = "Core" }, new() { Id = 6, Name = "Leer" }],
                Dates, ConflictCount: 0),
            step => _progress.Add($"{step.Number}/{step.Count} {step.Date:dd}{(step.Result is null ? string.Empty : $" {step.Result.Outcome}")}"),
            stop);

    [Fact]
    public async Task Books_every_day_with_the_confirmed_values()
    {
        var result = await BookAsync();

        Assert.Equal(Dates, result.Booked);
        Assert.False(result.WasStopped);
        Assert.Equal(["2026-06-01", "2026-06-02", "2026-06-03"], _timeEntries.Requests.Select(request => request.SpentOn));
        var first = _timeEntries.Requests[0];
        Assert.Equal((42, 9, 1.5, "Daily"), (first.IssueId, first.ActivityId, first.Hours, first.Comments));
        Assert.Equal((5, "Core"), (Assert.Single(first.CustomFields).Id, first.CustomFields[0].Value));
        Assert.Equal(["1/3 01", "1/3 01 Succeeded"], _progress.Take(2));
    }

    [Fact]
    public async Task A_refused_day_does_not_stop_the_others()
    {
        _timeEntries.Answers[1] = TimeEntryOutcome.Rejected;

        var result = await BookAsync();

        Assert.Equal([Dates[0], Dates[2]], result.Booked);
        Assert.Equal(Dates[1], Assert.Single(result.Failures).Date);
        Assert.False(result.WasStopped);
    }

    [Fact]
    public async Task An_unclear_answer_ends_the_series()
    {
        _timeEntries.Answers[1] = TimeEntryOutcome.Unknown;

        var result = await BookAsync();

        Assert.Equal([Dates[0]], result.Booked);
        Assert.Equal(Dates[1], result.Unknown?.Date);
        Assert.False(result.WasStopped);
        Assert.Equal(2, _timeEntries.Requests.Count);
    }

    [Fact]
    public async Task Stopping_finishes_the_day_that_is_being_sent()
    {
        using var stop = new CancellationTokenSource();
        _timeEntries.OnRequest = stop.Cancel;

        var result = await BookAsync(stop.Token);

        Assert.Equal([Dates[0]], result.Booked);
        Assert.True(result.WasStopped);
        Assert.Single(_timeEntries.Requests);
    }

    private sealed class AnsweringService : TimeEntryServiceStub
    {
        public Dictionary<int, TimeEntryOutcome> Answers { get; } = [];
        public List<TimeEntryRequest> Requests { get; } = [];
        public Action? OnRequest { get; set; }

        public override Task<TimeEntryOperationResult> CreateTimeEntryAsync(
            RedmineConnection connection, TimeEntryRequest request, CancellationToken cancellationToken = default)
        {
            Assert.False(cancellationToken.CanBeCanceled);
            Requests.Add(request);
            OnRequest?.Invoke();
            var outcome = Answers.GetValueOrDefault(Requests.Count - 1, TimeEntryOutcome.Succeeded);
            return Task.FromResult(new TimeEntryOperationResult { Outcome = outcome, Localized = LocalizedMessage.Literal(outcome.ToString()) });
        }
    }
}
