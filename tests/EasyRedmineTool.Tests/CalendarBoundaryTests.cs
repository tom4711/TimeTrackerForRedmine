namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

/// <summary>1 January 2027 is a Friday in ISO week 53 of 2026 and the first day of a quarter.</summary>
public class CalendarBoundaryTests
{
    private static readonly DateTime NewYear = new(2027, 1, 1);

    private readonly ManualClock _clock = new(new DateTimeOffset(NewYear.AddMinutes(1), TimeSpan.Zero));
    private readonly MemorySettings _settings = BookingLifecycleTests.CreateSettings();

    public CalendarBoundaryTests() => UiLanguages.Use("de");

    [Theory]
    [InlineData("2026-12-28", "2026-12-28")]
    [InlineData("2027-01-01", "2026-12-28")]
    [InlineData("2027-01-03", "2026-12-28")]
    [InlineData("2027-01-04", "2027-01-04")]
    public void A_week_starts_on_Monday(string date, string monday) =>
        Assert.Equal(Day(monday), WorkCalendar.MondayOf(Day(date).AddHours(13)));

    [Theory]
    [InlineData("2026-12-31", "2026-10-01")]
    [InlineData("2027-01-01", "2027-01-01")]
    [InlineData("2027-03-31", "2027-01-01")]
    [InlineData("2027-04-01", "2027-04-01")]
    public void A_quarter_has_three_months(string date, string start) =>
        Assert.Equal(Day(start), WorkCalendar.QuarterStartOf(Day(date)));

    [Fact]
    public void Work_days_leave_out_the_weekend() =>
        Assert.Equal(6, WorkCalendar.CountWorkDays(NewYear, Day("2027-01-08")));

    [Fact]
    public void The_week_page_shows_the_last_week_of_the_old_year()
    {
        using var week = new WeekOverviewViewModel(_settings, new TimeEntryServiceStub(), _clock);

        Assert.Equal("KW 53", week.Title);
        Assert.True(week.IsCurrentWeek);
        Assert.False(week.CanShowNextWeek);
        _clock.Now += TimeSpan.FromDays(3);
        Assert.True(week.CanShowNextWeek);
    }

    [Fact]
    public void The_summary_opens_the_new_quarter_with_the_shared_week()
    {
        using var summary = new WeeklySummaryViewModel(_settings, new TimeEntryServiceStub(), _clock);

        Assert.Equal(NewYear, summary.SelectedQuarterStart);
        Assert.True(summary.IsCurrentQuarter);
        var first = summary.ChartWeeks[0];
        Assert.Equal((2026, 53, true, false), (first.Year, first.Week, first.IsCurrentWeek, first.IsFuture));
        Assert.All(summary.ChartWeeks.Skip(1), week => Assert.True(week.IsFuture));
    }

    [Fact]
    public void A_series_reaches_back_across_the_new_year()
    {
        var service = new TimeEntryServiceStub();
        using var series = new SeriesBookingViewModel(_settings, service, new(service), _clock);

        series.ApplyLastWeekPresetCommand.Execute(null);

        Assert.Equal(NewYear, series.ToDate?.Date);
        Assert.Equal(Day("2026-12-25"), series.FromDate?.Date);
    }

    [Fact]
    public void The_ticket_list_calls_the_last_day_of_the_year_yesterday()
    {
        var row = new TicketListItemViewModel(new IssueDto { Id = 1, LastTimeEntryOn = Day("2026-12-31") }, isFavorite: false, _clock);

        Assert.Equal(UiText.Instance[TextKeys.TicketsRowLastBookedYesterday], row.LastBookedShort);
    }

    private static DateTime Day(string date) => RedmineDates.TryParseSpentOn(date)!.Value;
}
