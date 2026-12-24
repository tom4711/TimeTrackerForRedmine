namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

/// <summary>Timers, booking week and today's entries work without the booking page around them.</summary>
public class BookingPartsTests
{
    private static readonly DateTime Thursday = new(2026, 12, 24);

    private readonly ManualClock _clock = new(new DateTimeOffset(Thursday.AddHours(9), TimeSpan.Zero));
    private readonly MemorySettings _settings = BookingLifecycleTests.CreateSettings();
    private readonly BookingLifecycleTests.ControlledTimeService _service = new()
    {
        Entries = [new() { Id = 1, Issue_Id = 42, Hours = 2, Spent_On = RedmineDates.FormatSpentOn(Thursday) }]
    };

    [Fact]
    public void A_timer_can_be_started_and_followed()
    {
        var timers = new WorkTimerCoordinator(_settings, _clock);
        var changes = 0;
        timers.Changed += (_, _) => changes++;

        timers.Change((current, now) => WorkTimers.Start(current, new() { Id = 42, Subject = "Task" }, now));
        _clock.Now += TimeSpan.FromMinutes(90);
        timers.Tick();

        Assert.Equal(1, changes);
        Assert.Equal(TimeSpan.FromMinutes(90), timers.ElapsedFor(42));
        Assert.Null(timers.ElapsedFor(43));
        Assert.Equal(WorkTimers.Format(TimeSpan.FromMinutes(90)), Assert.Single(timers.ActiveTimers).ElapsedText);
    }

    [Fact]
    public async Task The_week_follows_the_chosen_date_and_reports_what_it_loaded()
    {
        DateTime? chosen = null;
        LoadedWeek? loaded = null;
        using var week = new BookingWeekViewModel(_settings, _service, date => chosen = date);
        week.Loaded += (_, value) => loaded = value;

        Assert.True(await week.ShowAsync(Thursday));
        Assert.Single(week.DayLines);
        Assert.Equal(new DateTime(2026, 12, 21), loaded?.Monday);

        week.ShowNextCommand.Execute(null);
        Assert.Equal(Thursday.AddDays(7), chosen);
    }

    [Fact]
    public async Task Todays_entries_load_on_their_own()
    {
        var page = new Page();
        using var today = new TodayEntriesViewModel(_settings, _service, _clock, page);

        Assert.True(await today.RefreshAsync());

        Assert.Equal(2, today.BookedHours);
        Assert.Equal(1, Assert.Single(today.Entries).EntryId);
        Assert.True(page.Status.IsEmpty);
    }

    private sealed class Page : IBookingPage
    {
        public LocalizedMessage Status { get; private set; }
        public void SetStatus(LocalizedMessage message) => Status = message;
        public void SetWarning(LocalizedMessage message) { }
        public Task RefreshAfterUnknownOutcomeAsync() => Task.CompletedTask;
    }
}
