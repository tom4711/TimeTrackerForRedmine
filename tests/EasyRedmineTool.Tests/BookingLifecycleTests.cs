namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Testing;

public class BookingLifecycleTests
{
    [Fact]
    public async Task Reload_during_post_preserves_row_and_prevents_duplicate_request()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService { PendingCreate = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.Comments = "draft";
        var first = row.CreateTimeEntryCommand.ExecuteAsync(null);
        vm.ReloadFavorites();
        var visible = Assert.Single(vm.FavoriteRows);
        var second = visible.CreateTimeEntryCommand.ExecuteAsync(null);
        var wasSubmitting = visible.IsSubmitting;
        service.PendingCreate.SetResult(new() { Success = true });
        await Task.WhenAll(first, second);
        Assert.Same(row, visible);
        Assert.True(wasSubmitting);
        Assert.Single(service.Created);
    }

    [Fact]
    public void Reload_preserves_custom_field_draft_and_detail_state()
    {
        var settings = CreateSettings();
        using var vm = new TimeEntriesViewModel(settings, new ControlledTimeService(), new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        row.CustomFields.Add(new(1, "Field", false, false, [], "draft value"));
        row.AreDetailsExpanded = true;
        vm.ShowAllTicketsViewCommand.Execute(null);
        var again = Assert.Single(vm.FavoriteRows);
        Assert.Same(row, again);
        Assert.Equal("draft value", Assert.Single(again.CustomFields).Value);
        Assert.True(again.AreDetailsExpanded);
    }

    [Fact]
    public void Reload_500_tickets_does_not_eagerly_request_form_data()
    {
        var settings = CreateSettings();
        settings.Value = settings.Value with { CachedTickets = Enumerable.Range(1, 500).Select(id => new IssueDto { Id = id, Subject = "Task" }).ToList() };
        var service = new ControlledTimeService();
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener()) { ShowFavoritesOnly = false };
        vm.ReloadFavorites();
        Assert.Equal(500, vm.FavoriteRows.Count);
        Assert.Equal(0, service.ActivityCalls);
        Assert.Equal(0, service.FieldCalls);
    }

    [Fact]
    public async Task Successful_post_stays_successful_when_local_defaults_write_fails()
    {
        var settings = CreateSettings(failUpdate: true);
        var service = new ControlledTimeService();
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.CustomFields.Add(new(1, "Field", false, false, [], "value"));
        row.Comments = "submitted";
        await row.CreateTimeEntryCommand.ExecuteAsync(null);
        Assert.Contains("gebucht", row.RowStatusMessage, StringComparison.Ordinal);
        Assert.Empty(row.Comments);
        Assert.Single(service.Created);
        Assert.True(service.EntryCalls > 0);
    }

    [Fact]
    public async Task Old_row_cannot_book_using_changed_connection_credentials()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService();
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var old = Assert.Single(vm.FavoriteRows);
        old.SelectedActivity = new() { Id = 1 };
        settings.Value = settings.Value with { BaseUrl = "https://other.example/" };
        settings.Value = settings.Value with { ApiKey = "other-key" };
        await old.CreateTimeEntryCommand.ExecuteAsync(null);
        Assert.Empty(service.Created);
    }

    [Fact]
    public async Task Today_response_from_previous_connection_is_not_published()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService { PendingEntries = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        var task = vm.TodayEntries.ReloadAsync();
        settings.Value = settings.Value with { BaseUrl = "https://other.example/" };
        service.PendingEntries.SetResult(new() { Success = true, Entries = [new() { Id = 7, Hours = 3, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }] });
        await task;
        Assert.Empty(vm.TodayEntries.Entries);
        Assert.Equal(0, vm.TodayEntries.BookedHours);
    }

    [Fact]
    public async Task Visible_form_loads_are_bounded_and_completed_forms_are_reused()
    {
        var settings = CreateSettings();
        settings.Value = settings.Value with { CachedTickets = Enumerable.Range(1, 12).Select(id => new IssueDto { Id = id }).ToList() };
        var service = new ControlledTimeService { PendingActivities = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener()) { ShowFavoritesOnly = false };
        vm.ReloadFavorites();
        var loads = vm.FavoriteRows.Select(row => row.EnsureFormLoadedAsync()).ToArray();
        Assert.Equal(4, service.ActivityCalls);
        service.PendingActivities.SetResult([new() { Id = 1 }]);
        await Task.WhenAll(loads);
        Assert.Equal(12, service.ActivityCalls);
        await vm.FavoriteRows[0].EnsureFormLoadedAsync();
        Assert.Equal(12, service.ActivityCalls);
    }

    [Fact]
    public async Task Edit_commit_is_not_reversed_when_defaults_cannot_be_saved()
    {
        var settings = CreateSettings(failUpdate: true);
        var service = new ControlledTimeService();
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        var row = new TodayTimeEntryRowViewModel(vm, vm.TodayEntries, new() { Id = 5, Issue_Id = 42, Hours = 2 }, null, settings, service);
        row.BeginEditCommand.Execute(null);
        row.SelectedActivity = new() { Id = 1 };
        row.CustomFields.Add(new(1, "Field", false, false, [], "value"));
        await row.SaveEditCommand.ExecuteAsync(null);
        Assert.False(row.IsEditing);
        Assert.True(service.EntryCalls > 0);
    }

    [Fact]
    public async Task User_comment_typed_during_post_remains_as_next_draft()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService { PendingCreate = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.Comments = "submitted";
        var create = row.CreateTimeEntryCommand.ExecuteAsync(null);
        row.Comments = "next draft";
        service.PendingCreate.SetResult(new() { Success = true });
        await create;
        Assert.Equal("submitted", Assert.Single(service.Created).Comments);
        Assert.Equal("next draft", row.Comments);
    }

    [Fact]
    public async Task Reactivating_card_while_old_viewport_load_cancels_retries_form_load()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService { PendingActivities = new() };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        using var viewport = new CancellationTokenSource();
        var first = row.EnsureFormLoadedAsync(viewport.Token);
        viewport.Cancel();
        var reactivated = row.EnsureFormLoadedAsync();
        service.PendingActivities.SetResult([new() { Id = 1 }]);
        await Task.WhenAll(first, reactivated);
        Assert.Single(row.Activities);
        Assert.NotNull(row.SelectedActivity);
        await row.EnsureFormLoadedAsync();
        Assert.Equal(2, service.ActivityCalls);
    }

    [Fact]
    public async Task Today_reload_preserves_edit_draft_and_row_identity()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService { Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }] };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.BeginEditCommand.Execute(null);
        row.Comments = "unsaved draft";
        await vm.TodayEntries.ReloadAsync();
        Assert.Same(row, Assert.Single(vm.TodayEntries.Entries));
        Assert.True(row.IsEditing);
        Assert.Equal("unsaved draft", row.Comments);
    }

    [Fact]
    public async Task Refresh_failure_after_edit_preserves_success_and_warns_without_removing_entry()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService { Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }] };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.BeginEditCommand.Execute(null);
        row.SelectedActivity = new() { Id = 1 };
        service.FailEntries = true;
        await row.SaveEditCommand.ExecuteAsync(null);
        Assert.Same(row, Assert.Single(vm.TodayEntries.Entries));
        Assert.False(row.IsEditing);
        Assert.Contains("commit succeeded", vm.StatusMessage, StringComparison.Ordinal);
        Assert.True(row.HasWarningMessage);
    }

    [Fact]
    public async Task Today_edit_reopen_preserves_the_committed_custom_field_snapshot()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today),
                Custom_Fields = [new() { Id = 17, Name = "Field", Value = "old" }] }]
        };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.BeginEditCommand.Execute(null);
        row.SelectedActivity = new() { Id = 1 };
        Assert.Single(row.CustomFields).Value = "new";
        await row.SaveEditCommand.ExecuteAsync(null);
        row.BeginEditCommand.Execute(null);
        Assert.Equal("new", Assert.Single(row.CustomFields).Value);
    }

    [Fact]
    public async Task Today_pending_update_retains_busy_identity_and_sends_only_once()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }],
            PendingUpdate = new()
        };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.BeginEditCommand.Execute(null);
        row.SelectedActivity = new() { Id = 1 };
        var update = row.SaveEditCommand.ExecuteAsync(null);
        await vm.TodayEntries.ReloadAsync();
        var visible = Assert.Single(vm.TodayEntries.Entries);
        Assert.Same(row, visible);
        Assert.True(visible.IsBusy);
        await visible.SaveEditCommand.ExecuteAsync(null);
        Assert.Equal(1, service.UpdateCalls);
        service.PendingUpdate.SetResult(new() { Success = true });
        await update;
    }

    [Fact]
    public async Task Today_delete_success_survives_failed_refresh_and_does_not_send_again()
    {
        var settings = CreateSettings();
        var service = new ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }]
        };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        service.FailEntries = true;
        await row.ConfirmDeleteCommand.ExecuteAsync(null);
        Assert.Empty(vm.TodayEntries.Entries);
        Assert.True(vm.HasWarningMessage);
        Assert.Contains("delete committed", vm.StatusMessage, StringComparison.Ordinal);
        await row.ConfirmDeleteCommand.ExecuteAsync(null);
        Assert.Equal(1, service.DeleteCalls);
    }

    [Fact]
    public async Task Unknown_booking_result_shows_the_entry_that_arrived_and_keeps_the_input()
    {
        var service = new ControlledTimeService { PendingCreate = new() };
        using var vm = new TimeEntriesViewModel(CreateSettings(), service, new RecordingLinkOpener());
        vm.ReloadFavorites();
        var row = Assert.Single(vm.FavoriteRows);
        row.SelectedActivity = new() { Id = 1 };
        row.Comments = "Notiz";
        var booking = row.CreateTimeEntryCommand.ExecuteAsync(null);
        service.Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }];

        service.PendingCreate.SetResult(new() { Outcome = TimeEntryOutcome.Unknown, Message = "unclear" });
        await booking;

        Assert.Single(vm.TodayEntries.Entries);
        Assert.Single(vm.Week.DayLines);
        Assert.Equal("Notiz", row.Comments);
        Assert.Equal("unclear", row.RowStatusMessage);
        Assert.Equal("unclear", vm.StatusMessage);
    }

    [Fact]
    public async Task Unknown_delete_result_removes_the_row_when_the_server_no_longer_has_it()
    {
        var service = new ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }],
            DeleteResult = new() { Outcome = TimeEntryOutcome.Unknown, Message = "unclear" }
        };
        using var vm = new TimeEntriesViewModel(CreateSettings(), service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.RequestDeleteCommand.Execute(null);
        service.Entries = [];

        await row.ConfirmDeleteCommand.ExecuteAsync(null);

        Assert.Empty(vm.TodayEntries.Entries);
        Assert.Equal("unclear", vm.StatusMessage);
    }

    [Fact]
    public async Task Unknown_update_result_shows_the_hours_the_server_has_and_keeps_the_edit_open()
    {
        var service = new ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }],
            PendingUpdate = new()
        };
        using var vm = new TimeEntriesViewModel(CreateSettings(), service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.BeginEditCommand.Execute(null);
        row.SelectedActivity = new() { Id = 1 };
        row.Hours = "3";
        var saving = row.SaveEditCommand.ExecuteAsync(null);
        service.Entries = [new() { Id = 10, Issue_Id = 42, Hours = 3, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }];

        service.PendingUpdate.SetResult(new() { Outcome = TimeEntryOutcome.Unknown, Message = "unclear" });
        await saving;

        Assert.Equal(3, vm.TodayEntries.BookedHours);
        Assert.Equal(UiFormats.Hours(3), row.HoursDisplay);
        Assert.True(row.IsEditing);
        Assert.Equal("3", row.Hours);
        Assert.Equal("unclear", vm.StatusMessage);
    }

    [Fact]
    public async Task Today_defaults_failure_remains_visible_on_reconciled_row()
    {
        var settings = CreateSettings(failUpdate: true);
        var service = new ControlledTimeService
        {
            Entries = [new() { Id = 10, Issue_Id = 42, Hours = 1, Spent_On = RedmineDates.FormatSpentOn(DateTime.Today) }]
        };
        using var vm = new TimeEntriesViewModel(settings, service, new RecordingLinkOpener());
        await vm.TodayEntries.ReloadAsync();
        var row = Assert.Single(vm.TodayEntries.Entries);
        row.BeginEditCommand.Execute(null);
        row.SelectedActivity = new() { Id = 1 };
        row.CustomFields.Add(new(17, "Field", false, false, [], "value"));
        await row.SaveEditCommand.ExecuteAsync(null);
        Assert.Same(row, Assert.Single(vm.TodayEntries.Entries));
        Assert.True(row.HasWarningMessage);
        Assert.Contains("commit succeeded", vm.StatusMessage, StringComparison.Ordinal);
    }

    internal static MemorySettings CreateSettings(bool failUpdate = false) => new(new AppSettings
    {
        BaseUrl = "https://redmine.example/", ApiKey = "key", FavoriteTicketIds = [42],
        CachedTickets = [new IssueDto { Id = 42, Subject = "Task" }]
    }) { FailUpdate = failUpdate };

    internal sealed class ControlledTimeService : TimeEntryServiceStub
    {
        public TaskCompletionSource<TimeEntryOperationResult>? PendingCreate { get; set; }
        public TaskCompletionSource<TimeEntryOperationResult>? PendingUpdate { get; set; }
        public int UpdateCalls { get; private set; }
        public TaskCompletionSource<TimeEntryLoadResult>? PendingEntries { get; set; }
        public List<TimeEntryRequest> Created { get; } = [];
        public TaskCompletionSource<IReadOnlyList<TimeEntryActivityDto>>? PendingActivities { get; set; }
        // Form loads run concurrently on thread-pool continuations once PendingActivities completes.
        private int _activityCalls;
        private int _fieldCalls;
        public int ActivityCalls => Volatile.Read(ref _activityCalls);
        public int FieldCalls => Volatile.Read(ref _fieldCalls);
        public IReadOnlyList<TimeEntryDto> Entries { get; set; } = [];
        public bool FailEntries { get; set; }
        public int EntryCalls { get; private set; }
        public int DeleteCalls { get; private set; }
        public TimeEntryOperationResult DeleteResult { get; set; } = new() { Success = true, Message = "delete committed" };
        public override Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(RedmineConnection connection, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _activityCalls);
            return PendingActivities?.Task ?? Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([new() { Id = 1, Name = "Dev" }]);
        }
        public override Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(RedmineConnection connection, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _fieldCalls);
            return Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);
        }
        public override Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(RedmineConnection connection, DateTime from, DateTime to, CancellationToken cancellationToken = default)
        {
            EntryCalls++;
            return PendingEntries?.Task ?? Task.FromResult(new TimeEntryLoadResult { Success = !FailEntries, Entries = Entries, Message = "refresh failed" });
        }
        public override Task<TimeEntryOperationResult> CreateTimeEntryAsync(RedmineConnection connection, TimeEntryRequest request, CancellationToken cancellationToken = default)
        {
            Created.Add(request);
            return PendingCreate?.Task ?? Task.FromResult(new TimeEntryOperationResult { Success = true });
        }
        public override Task<TimeEntryOperationResult> UpdateTimeEntryAsync(RedmineConnection connection, int timeEntryId, TimeEntryRequest request, CancellationToken cancellationToken = default)
        {
            UpdateCalls++;
            return PendingUpdate?.Task ?? Task.FromResult(new TimeEntryOperationResult { Success = true, Message = "commit succeeded" });
        }
        public override Task<TimeEntryOperationResult> DeleteTimeEntryAsync(RedmineConnection connection, int timeEntryId, CancellationToken cancellationToken = default)
        {
            DeleteCalls++;
            return Task.FromResult(DeleteResult);
        }
    }
}
