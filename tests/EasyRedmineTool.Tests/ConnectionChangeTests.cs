namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

/// <summary>No shell is involved: every view model notices another connection by itself.</summary>
public class ConnectionChangeTests
{
    private readonly MemorySettings _settings = BookingLifecycleTests.CreateSettings();

    private readonly BookingLifecycleTests.ControlledTimeService _service = new()
    {
        Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }]
    };

    private void SwitchConnection() => _settings.Value = _settings.Value with
    {
        BaseUrl = "https://other.example/",
        CachedTickets = [new IssueDto { Id = 7, Subject = "Other server" }],
        FavoriteTicketIds = [7],
        LastLoadedTicketIds = [7]
    };

    [Fact]
    public async Task Booking_forgets_the_rows_and_hours_without_asking_the_new_server()
    {
        using var vm = new TimeEntriesViewModel(_settings, _service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        await vm.TodayEntries.ReloadAsync();
        vm.SelectedRow = Assert.Single(vm.FavoriteRows);
        await vm.Week.LoadTask;
        Assert.Equal(1, vm.TodayEntries.BookedHours);

        var requests = _service.EntryCalls;

        SwitchConnection();

        Assert.Equal(requests, _service.EntryCalls);
        Assert.Empty(vm.FavoriteRows);
        Assert.Null(vm.SelectedRow);
        Assert.Empty(vm.TodayEntries.Entries);
        Assert.Empty(vm.Week.Weekdays);
        Assert.Equal(0, vm.TodayEntries.BookedHours);
        vm.ReloadFavorites();
        Assert.Equal(7, Assert.Single(vm.FavoriteRows).Ticket.Id);
    }

    [Fact]
    public void The_ticket_list_shows_the_tickets_of_the_new_connection()
    {
        using var vm = new TicketListViewModel(new TicketServiceStub(), _settings, new RecordingLinkOpener());

        SwitchConnection();

        Assert.Equal(7, Assert.Single(vm.Tickets).Ticket.Id);
    }

    [Fact]
    public async Task The_quarter_is_cleared()
    {
        using var vm = new WeeklySummaryViewModel(_settings, _service);
        await vm.ReloadWeeklySummaryAsync();
        Assert.True(vm.HasLoadedData);

        SwitchConnection();

        Assert.False(vm.HasLoadedData);
        Assert.Empty(vm.WeeklyHours);
    }

    [Fact]
    public async Task The_weeks_of_the_phone_are_cleared()
    {
        using var recent = new RecentWeeksViewModel(_settings, _service);
        using var week = new WeekOverviewViewModel(_settings, _service);
        await recent.ReloadAsync();
        await week.ReloadAsync();
        Assert.True(recent.HasLoadedData && week.IsLoaded);

        SwitchConnection();

        Assert.False(recent.HasLoadedData);
        Assert.False(week.IsLoaded);
    }

    [Fact]
    public void Series_booking_forgets_the_ticket()
    {
        using var vm = new SeriesBookingViewModel(_settings, _service, new(_service));
        vm.PrepareView();
        vm.SelectedTicket = Assert.Single(vm.Tickets);

        SwitchConnection();

        Assert.Null(vm.SelectedTicket);
        Assert.Empty(vm.Tickets);
    }

    [Fact]
    public void A_closed_view_model_no_longer_reacts()
    {
        var vm = new TicketListViewModel(new TicketServiceStub(), _settings, new RecordingLinkOpener());
        var before = vm.Tickets.Select(item => item.Ticket.Id).ToList();
        vm.Dispose();

        SwitchConnection();

        Assert.Equal(before, vm.Tickets.Select(item => item.Ticket.Id));
    }

    [Fact]
    public async Task A_form_load_ends_when_the_booking_view_model_is_closed()
    {
        var vm = new TimeEntriesViewModel(_settings, _service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        vm.Dispose();

        var load = Task.Run(() => row.EnsureFormLoadedAsync(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

        await load.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
