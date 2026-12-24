namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;
using Microsoft.Extensions.Logging.Abstractions;

public class WorkTimerTests
{
    private static (TimeEntriesViewModel, MemorySettings, BookingLifecycleTests.ControlledTimeService, ManualClock) Create()
    {
        UiLanguages.Use("de");
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new BookingLifecycleTests.ControlledTimeService();
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
        var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener(), clock);
        vm.ReloadFavorites();
        return (vm, settings, service, clock);
    }

    [Fact]
    public void Starting_a_second_timer_pauses_the_first()
    {
        var now = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);
        var timers = WorkTimers.Start([], new IssueDto { Id = 1 }, now);
        timers = WorkTimers.Start(timers, new IssueDto { Id = 2 }, now.AddMinutes(30));

        Assert.Null(timers[0].RunningSinceUtc);
        Assert.Equal(TimeSpan.FromMinutes(30), WorkTimers.Elapsed(timers[0], now.AddHours(5)));
        Assert.Equal(TimeSpan.FromMinutes(15), WorkTimers.Elapsed(timers[1], now.AddMinutes(45)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 0.01)]
    [InlineData(5400, 1.5)]
    [InlineData(4500, 1.25)]
    public void Elapsed_time_is_booked_as_hours_with_two_decimals(int seconds, double hours) =>
        Assert.Equal(hours, WorkTimers.ToHours(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Ticking_updates_the_shown_time()
    {
        var (vm, _, _, clock) = Create();
        using var _vm = vm;
        var row = Assert.Single(vm.FavoriteRows);

        row.StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromSeconds(3723));
        vm.Tick();

        Assert.True(row.IsTimerRunning);
        Assert.Equal("1:02:03", row.TimerElapsedText);
        Assert.Equal("1:02:03", Assert.Single(vm.Timers.ActiveTimers).ElapsedText);
    }

    [Fact]
    public async Task Taken_over_time_fills_the_form_and_leaves_with_the_booking()
    {
        var (vm, settings, service, clock) = Create();
        using var _vm = vm;
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromMinutes(75));

        row.TakeOverTimerCommand.Execute(null);

        Assert.Equal("1,25", row.Hours);
        Assert.True(row.IsTimerPaused);
        await row.CreateTimeEntryCommand.ExecuteAsync(null);
        Assert.Equal(1.25, Assert.Single(service.Created).Hours);
        Assert.Empty(settings.Value.WorkTimers);
        Assert.False(row.HasTimer);
    }

    [Fact]
    public async Task Failed_booking_keeps_the_measured_time()
    {
        var (vm, settings, service, clock) = Create();
        using var _vm = vm;
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromHours(1));
        row.TakeOverTimerCommand.Execute(null);
        service.PendingCreate = new();
        var booking = row.CreateTimeEntryCommand.ExecuteAsync(null);
        service.PendingCreate.SetResult(new() { Success = false, Message = "rejected" });
        await booking;

        Assert.Equal(3600, Assert.Single(settings.Value.WorkTimers).AccumulatedSeconds);
    }

    [Fact]
    public async Task Time_measured_after_taking_over_stays_on_the_timer()
    {
        var (vm, settings, _, clock) = Create();
        using var _vm = vm;
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromHours(1));
        row.TakeOverTimerCommand.Execute(null);
        row.StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromMinutes(10));

        await row.CreateTimeEntryCommand.ExecuteAsync(null);
        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.True(row.IsTimerRunning);
        Assert.Equal("0:15:00", row.TimerElapsedText);
        Assert.Single(settings.Value.WorkTimers);
    }

    [Fact]
    public void Ticket_with_a_timer_stays_bookable_after_it_left_the_list()
    {
        var (vm, settings, _, _) = Create();
        using var _vm = vm;
        vm.FavoriteRows[0].StartTimerCommand.Execute(null);
        settings.Value = settings.Value with { CachedTickets = [] };
        settings.Value = settings.Value with { FavoriteTicketIds = [] };

        vm.SelectTimerTicket(42);

        Assert.Equal(42, vm.SelectedRow?.Ticket.Id);
        Assert.Equal("Task", vm.SelectedRow!.Ticket.Subject);
    }

    [Fact]
    public void Forgotten_timer_can_be_stopped_at_the_time_the_app_was_closed()
    {
        var (vm, settings, _, clock) = Create();
        using var _vm = vm;
        vm.FavoriteRows[0].StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromMinutes(20));
        vm.Timers.MarkAppClosed();
        clock.Advance(TimeSpan.FromHours(14));

        vm.Timers.ShowTimerReminder();

        Assert.True(vm.Timers.IsTimerReminderVisible);
        Assert.Equal("14:20:00", vm.Timers.PromptElapsedText);
        Assert.Equal("Nur bis zum Schließen zählen (0:20:00)", vm.Timers.StopAtCloseLabel);
        // An unanswered question is not overwritten by leaving the app again.
        vm.Timers.MarkAppClosed();
        vm.Timers.PauseReminderTimerAtCloseCommand.Execute(null);

        Assert.False(vm.Timers.IsTimerPromptVisible);
        var timer = Assert.Single(settings.Value.WorkTimers);
        Assert.Null(timer.RunningSinceUtc);
        Assert.Equal(1200, timer.AccumulatedSeconds);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(5, true)]
    public void Coming_back_to_the_app_asks_only_after_a_long_absence(int hours, bool asks)
    {
        var (vm, _, _, clock) = Create();
        using var _vm = vm;
        vm.FavoriteRows[0].StartTimerCommand.Execute(null);
        vm.Timers.MarkAppClosed();
        clock.Advance(TimeSpan.FromHours(hours));

        vm.OnAppResumed();

        Assert.Equal(asks, vm.Timers.IsTimerReminderVisible);
        Assert.True(vm.FavoriteRows[0].IsTimerRunning);
    }

    [Fact]
    public void Quitting_asks_and_can_pause_keep_or_cancel()
    {
        var (vm, settings, _, clock) = Create();
        using var _vm = vm;
        var quits = 0;
        vm.Timers.QuitConfirmed += (_, _) => quits++;
        Assert.False(vm.Timers.ShouldAskBeforeQuit);
        vm.FavoriteRows[0].StartTimerCommand.Execute(null);
        clock.Advance(TimeSpan.FromMinutes(10));

        vm.Timers.AskBeforeQuit();
        Assert.True(vm.Timers.IsQuitQuestionVisible);
        vm.Timers.CancelQuitCommand.Execute(null);
        Assert.Equal(0, quits);
        Assert.Null(settings.Value.WorkTimers[0].AppClosedUtc);

        vm.Timers.AskBeforeQuit();
        vm.Timers.KeepAndQuitCommand.Execute(null);
        Assert.Equal(1, quits);
        Assert.NotNull(settings.Value.WorkTimers[0].RunningSinceUtc);
        Assert.NotNull(settings.Value.WorkTimers[0].AppClosedUtc);

        vm.Timers.AskBeforeQuit();
        vm.Timers.PauseAndQuitCommand.Execute(null);
        Assert.Equal(2, quits);
        Assert.Null(settings.Value.WorkTimers[0].RunningSinceUtc);
        Assert.False(vm.Timers.ShouldAskBeforeQuit);
    }

    [Fact]
    public async Task Timers_survive_a_restart_and_are_dropped_with_the_connection()
    {
        var directory = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(directory, "settings.json");
        var logger = NullLogger<AppSettingsService>.Instance;
        var started = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);
        try
        {
            var first = new AppSettingsService(path, logger, secretStore: null);
            first.Update(s => s with { BaseUrl = "https://redmine.example", ApiKey = "one" });
            first.Update(s => s with { WorkTimers = WorkTimers.Start(s.WorkTimers, new IssueDto { Id = 7, Subject = "Kept" }, started) });
            await first.FlushAsync();

            var second = new AppSettingsService(path, logger, secretStore: null);
            await second.InitializeAsync();
            var timer = Assert.Single(second.Load().WorkTimers);
            Assert.Equal(TimeSpan.FromHours(2), WorkTimers.Elapsed(timer, started.AddHours(2)));

            second.Update(s => s with { ApiKey = "two" });
            Assert.Empty(second.Load().WorkTimers);
            await second.FlushAsync();
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
}
