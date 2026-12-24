namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

public class ConnectionBoundaryTests
{
    [Fact]
    public async Task Ticket_response_cannot_persist_into_a_changed_connection()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new PendingTickets();
        using var vm = new TicketListViewModel(service, settings, new RecordingLinkOpener());
        var load = vm.LoadTicketsCommand.ExecuteAsync(null);
        settings.Value = settings.Value with { BaseUrl = "https://other.example/", CachedTickets = [] };
        service.Result.SetResult(new() { Tickets = [new() { Id = 99, Subject = "old server" }] });
        await load;
        Assert.Empty(vm.Tickets);
        Assert.Empty(settings.Value.CachedTickets);
    }

    [Fact]
    public async Task Reload_connection_clears_busy_state_even_when_old_service_ignores_cancellation()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new PendingTickets();
        using var vm = new TicketListViewModel(service, settings, new RecordingLinkOpener());
        var load = vm.LoadTicketsCommand.ExecuteAsync(null);
        settings.Value = settings.Value with { BaseUrl = "https://other.example/", CachedTickets = [] };
        Assert.False(vm.IsBusy);
        service.Result.SetResult(new() { Tickets = [new() { Id = 99 }] });
        await load;
        Assert.Empty(vm.Tickets);
    }

    [Fact]
    public async Task Weekly_response_cannot_publish_after_connection_change()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new BookingLifecycleTests.ControlledTimeService { PendingEntries = new() };
        using var vm = new WeeklySummaryViewModel(settings, service);
        var load = vm.ReloadWeeklySummaryAsync();
        settings.Value = settings.Value with { ApiKey = "different-account" };
        service.PendingEntries.SetResult(new() { Success = true, Entries = [new() { Id = 1, Hours = 7, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }] });
        await load;
        Assert.False(vm.HasLoadedData);
        Assert.Empty(vm.WeeklyHours);
    }

    [Fact]
    public async Task Committed_old_post_does_not_update_new_connection_cache_or_overview()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new BookingLifecycleTests.ControlledTimeService { PendingCreate = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var old = Assert.Single(vm.FavoriteRows);
        old.SelectedActivity = new() { Id = 1 };
        var create = old.CreateTimeEntryCommand.ExecuteAsync(null);
        settings.Value = settings.Value with { ApiKey = "different-account" };
        settings.Value = settings.Value with { CachedTickets = [new() { Id = 42, Subject = "new account" }] };
        vm.ReloadFavorites();
        var callsAfterSwitch = service.EntryCalls;
        service.PendingCreate.SetResult(new() { Success = true });
        await create;
        Assert.Null(Assert.Single(settings.Value.CachedTickets).LastTimeEntryOn);
        Assert.Equal(callsAfterSwitch, service.EntryCalls);
        Assert.NotSame(old, Assert.Single(vm.FavoriteRows));
    }

    [Fact]
    public async Task Detached_today_entry_cannot_delete_against_new_connection()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new BookingLifecycleTests.ControlledTimeService();
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        var row = new TodayTimeEntryRowViewModel(vm, vm.TodayEntries, new() { Id = 99 }, null, settings, service);
        settings.Value = settings.Value with { BaseUrl = "https://other.example/" };
        await row.ConfirmDeleteCommand.ExecuteAsync(null);
        Assert.Equal(0, service.DeleteCalls);
    }

    [Fact]
    public async Task Old_post_cannot_publish_after_switch_away_and_back()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new BookingLifecycleTests.ControlledTimeService { PendingCreate = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var old = Assert.Single(vm.FavoriteRows);
        old.SelectedActivity = new() { Id = 1 };
        var create = old.CreateTimeEntryCommand.ExecuteAsync(null);
        settings.Value = settings.Value with { ApiKey = "other" };
        vm.ReloadFavorites();
        settings.Value = settings.Value with { ApiKey = "key" };
        settings.Value = settings.Value with { CachedTickets = [new() { Id = 42 }] };
        vm.ReloadFavorites();
        var callsAfterSwitch = service.EntryCalls;
        service.PendingCreate.SetResult(new() { Success = true });
        await create;
        Assert.Null(Assert.Single(settings.Value.CachedTickets).LastTimeEntryOn);
        Assert.Equal(callsAfterSwitch, service.EntryCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Old_status_failure_cannot_replace_new_connection_filters(bool apiError)
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new PendingTickets();
        using var vm = new TicketListViewModel(service, settings, new RecordingLinkOpener());
        service.PendingStatus = new();
        var old = vm.ReloadStatusFilterOptionsAsync();
        settings.Value = settings.Value with { BaseUrl = "https://other.example/" };
        Assert.Contains(vm.StatusFilterOptions, option => option.Value.StatusId == 7);
        service.PendingStatus.SetException(apiError
            ? new EasyRedmineTool.Core.Api.RedmineApiException("statuses") { StatusCode = 500, StatusText = LocalizedMessage.Literal("old failure") }
            : new InvalidOperationException("old failure"));
        await old;
        Assert.Contains(vm.StatusFilterOptions, option => option.Value.StatusId == 7);
        Assert.DoesNotContain("old failure", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Direct_today_reload_after_connection_change_creates_current_rows()
    {
        var settings = BookingLifecycleTests.CreateSettings();
        var service = new BookingLifecycleTests.ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }]
        };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var original = Assert.Single(vm.TodayEntries.Entries);
        settings.Value = settings.Value with { ApiKey = "other" };
        await vm.TodayEntries.ReloadAsync();
        Assert.NotSame(original, Assert.Single(vm.TodayEntries.Entries));
    }

    private sealed class PendingTickets : TicketServiceStub
    {
        public TaskCompletionSource<TicketListLoadResult> Result { get; } = new();
        public TaskCompletionSource<IReadOnlyList<StatusDto>>? PendingStatus { get; set; }
        public override Task<TicketListLoadResult> GetTicketsForListAsync(RedmineConnection connection, TicketLoadFilter filter, CancellationToken cancellationToken = default) => Result.Task;
        public override Task<IReadOnlyList<StatusDto>> GetIssueStatusesAsync(RedmineConnection connection, CancellationToken cancellationToken = default) =>
            connection.BaseUrl.Contains("other", StringComparison.Ordinal) ? Task.FromResult<IReadOnlyList<StatusDto>>([new() { Id = 7, Name = "B status" }]) : PendingStatus?.Task ?? Task.FromResult<IReadOnlyList<StatusDto>>([]);
    }
}
