namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.ViewModels;

public class WeekOverviewViewModelTests
{
    private static readonly DateTime Monday = BookingWeek.MondayOf(DateTime.Today);

    private static TimeEntryDto Entry(int issue, double hours, DateTime date) =>
        new() { Issue_Id = issue, Hours = hours, Spent_On = RedmineDates.FormatSpentOn(date) };

    private static (WeekOverviewViewModel, BookingLifecycleTests.MemorySettings, BookingLifecycleTests.ControlledTimeService) Create()
    {
        UiLanguages.Use("de");
        var settings = new BookingLifecycleTests.MemorySettings();
        var service = new BookingLifecycleTests.ControlledTimeService();
        return (new WeekOverviewViewModel(settings, service), settings, service);
    }

    [Fact]
    public async Task Sums_the_week_per_day_and_ticket_against_the_weekly_target()
    {
        var (vm, _, service) = Create();
        using var _vm = vm;
        service.Entries =
        [
            Entry(42, 6, Monday), Entry(7, 4, Monday), Entry(42, 2.5, Monday.AddDays(1)),
            Entry(42, 8, Monday.AddDays(-1))
        ];

        await vm.ReloadAsync();

        Assert.Equal(12.5, vm.TotalHours);
        Assert.Equal("12,5 h von 40 h", vm.TotalLabel);
        Assert.Equal("noch 27,5 h bis zum Ziel", vm.TargetCaption);
        // Monday to Friday; the weekend only appears when something was booked there.
        Assert.Equal(5, vm.Days.Count);
        Assert.Equal(1, vm.Days[0].Share);
        Assert.Equal(0.25, vm.Days[1].Share);
        Assert.Collection(vm.Tickets,
            first => { Assert.Equal(42, first.IssueId); Assert.Equal("8,5 h", first.HoursDisplay); Assert.Equal("Task", first.Subject); },
            second => Assert.Equal(7, second.IssueId));
    }

    [Fact]
    public async Task Weekend_days_appear_when_booked()
    {
        var (vm, _, service) = Create();
        using var _vm = vm;
        service.Entries = [Entry(42, 2, Monday.AddDays(5))];

        await vm.ReloadAsync();

        Assert.Equal(6, vm.Days.Count);
    }

    [Fact]
    public async Task Failed_load_shows_no_figures_instead_of_zero()
    {
        var (vm, _, service) = Create();
        using var _vm = vm;
        service.FailEntries = true;

        await vm.ReloadAsync();

        Assert.True(vm.HasError);
        Assert.Equal("–", vm.TotalLabel);
        Assert.False(vm.IsEmpty);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Answer_for_a_week_that_is_no_longer_shown_is_ignored()
    {
        var (vm, _, service) = Create();
        using var _vm = vm;
        var slow = service.PendingEntries = new();
        var first = vm.ReloadAsync();
        service.PendingEntries = null;
        service.Entries = [Entry(42, 3, Monday.AddDays(-7))];
        await vm.ShowPreviousWeekCommand.ExecuteAsync(null);

        slow.SetResult(new() { Success = true, Entries = [Entry(42, 9, Monday)] });
        await first;

        Assert.Equal(3, vm.TotalHours);
        Assert.False(vm.IsCurrentWeek);
        Assert.True(vm.CanShowNextWeek);
    }

    [Fact]
    public async Task Reset_drops_the_entries_of_the_previous_connection()
    {
        var (vm, settings, service) = Create();
        using var _vm = vm;
        service.Entries = [Entry(42, 3, Monday)];
        await vm.ReloadAsync();

        settings.Value.ApiKey = string.Empty;
        vm.Reset();

        Assert.False(vm.IsLoaded);
        Assert.Empty(vm.Tickets);
    }
}
