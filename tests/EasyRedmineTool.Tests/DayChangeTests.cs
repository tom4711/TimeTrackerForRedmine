namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

/// <summary>The app stays open overnight, on the desktop or in the background of a phone.</summary>
public class DayChangeTests
{
    private static readonly DateTime Wednesday = new(2026, 12, 23);
    private static readonly DateTime Thursday = new(2026, 12, 24);

    private static (TimeEntriesViewModel, BookingLifecycleTests.ControlledTimeService, ManualClock) Create()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        settings.Value = settings.Value with
        {
            FavoriteTicketIds = [42, 43],
            CachedTickets = [.. settings.Value.CachedTickets, new IssueDto { Id = 43, Subject = "Other" }]
        };
        var service = new BookingLifecycleTests.ControlledTimeService
        {
            Entries =
            [
                new() { Id = 1, Issue_Id = 42, Hours = 5, Spent_On = RedmineDates.FormatSpentOn(Wednesday) },
                new() { Id = 2, Issue_Id = 42, Hours = 2, Spent_On = RedmineDates.FormatSpentOn(Thursday) }
            ]
        };
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 23, 23, 59, 0, TimeSpan.Zero));
        var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener()) { Clock = clock };
        vm.ReloadFavorites();
        return (vm, service, clock);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Untouched_booking_date_moves_to_the_new_day(bool fromBackground)
    {
        var (vm, _, clock) = Create();
        using var _vm = vm;
        await vm.ReloadTodayBookedHoursAsync();
        Assert.Equal(Wednesday, vm.SelectedRow!.SpentOn);
        Assert.Equal(5, vm.TodayBookedHours);
        clock.Now = clock.Now.AddMinutes(2);

        if (fromBackground) vm.OnAppResumed();
        else vm.TickTimers();

        Assert.Equal(Thursday, vm.SelectedRow.SpentOn);
        Assert.True(vm.SelectedRow.IsSpentOnToday);
        Assert.Equal(2, vm.TodayBookedHours);
        vm.SelectedRow = vm.FilteredFavoriteRows.First(row => row != vm.SelectedRow);
        Assert.Equal(Thursday, vm.SelectedRow.SpentOn);
    }

    [Fact]
    public void Chosen_booking_date_survives_midnight_and_a_ticket_change()
    {
        var (vm, _, clock) = Create();
        using var _vm = vm;
        var chosen = new DateTime(2026, 12, 21);
        vm.SelectedRow!.SpentOn = chosen;
        clock.Now = clock.Now.AddMinutes(2);

        vm.TickTimers();

        Assert.Equal(chosen, vm.SelectedRow.SpentOn);
        vm.SelectedRow = vm.FilteredFavoriteRows.First(row => row != vm.SelectedRow);
        Assert.Equal(chosen, vm.SelectedRow.SpentOn);
    }

    [Fact]
    public void Today_and_yesterday_highlights_follow_the_calendar()
    {
        var (vm, _, clock) = Create();
        using var _vm = vm;
        var row = vm.SelectedRow!;
        row.SetSpentOnYesterdayCommand.Execute(null);
        Assert.True(row.IsSpentOnYesterday);
        var changed = new List<string?>();
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        clock.Now = clock.Now.AddMinutes(2);

        vm.TickTimers();

        Assert.False(row.IsSpentOnYesterday);
        Assert.True(row.IsSpentOnOtherDate);
        Assert.Contains(nameof(row.IsSpentOnYesterday), changed);
        Assert.Contains(nameof(row.IsSpentOnOtherDate), changed);
        row.SetSpentOnTodayCommand.Execute(null);
        Assert.Equal(Thursday, row.SpentOn);
    }

    [Fact]
    public async Task Yesterdays_hours_disappear_even_when_the_new_day_cannot_be_loaded()
    {
        var (vm, service, clock) = Create();
        using var _vm = vm;
        await vm.ReloadTodayBookedHoursAsync();
        service.FailEntries = true;
        clock.Now = clock.Now.AddMinutes(2);

        vm.TickTimers();

        Assert.Equal(0, vm.TodayBookedHours);
        Assert.Empty(vm.TodayTimeEntries);
    }

    [Fact]
    public async Task Booking_reloads_the_current_week_once_for_both_views()
    {
        var (vm, service, _) = Create();
        using var _vm = vm;
        await vm.BookingWeekTask;
        vm.SelectedRow!.SelectedActivity = new() { Id = 1 };
        var calls = service.EntryCalls;

        await vm.SelectedRow.CreateTimeEntryCommand.ExecuteAsync(null);

        Assert.Equal(calls + 1, service.EntryCalls);
        Assert.Equal(5, vm.TodayBookedHours);
    }

    [Fact]
    public async Task Deleting_an_entry_updates_the_week_strip_too()
    {
        var (vm, service, _) = Create();
        using var _vm = vm;
        await vm.BookingWeekTask;
        await vm.ReloadTodayBookedHoursAsync();
        Assert.Single(vm.BookingDayLines);
        var row = Assert.Single(vm.TodayTimeEntries);
        service.Entries = [];

        await row.ConfirmDeleteCommand.ExecuteAsync(null);

        Assert.Empty(vm.BookingDayLines);
    }

    [Fact]
    public void Ticking_within_a_day_loads_nothing()
    {
        var (vm, service, clock) = Create();
        using var _vm = vm;
        var calls = service.EntryCalls;
        clock.Now = clock.Now.AddSeconds(30);

        vm.TickTimers();

        Assert.Equal(calls, service.EntryCalls);
    }
}
