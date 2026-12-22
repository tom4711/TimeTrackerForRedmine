namespace EasyRedmineTool.Core.ViewModels;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Tickets;

using System.Collections.ObjectModel;

public partial class TimeEntriesViewModel
{
    private List<WorkTimerState> _timers = [];

    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    internal DateTime UtcNow => Clock.GetUtcNow().UtcDateTime;

    public ObservableCollection<ActiveTimerViewModel> ActiveTimers { get; } = [];

    public bool HasActiveTimers => ActiveTimers.Count > 0;

    internal WorkTimerState? TimerFor(int issueId) => _timers.FirstOrDefault(timer => timer.IssueId == issueId);

    /// <summary>Reads the stored timers again and updates everything that shows them.</summary>
    public void RefreshTimers()
    {
        _timers = _appSettingsService.Load().WorkTimers;
        ActiveTimers.Clear();
        foreach (var timer in _timers.OrderByDescending(timer => timer.RunningSinceUtc.HasValue))
        {
            ActiveTimers.Add(new ActiveTimerViewModel(timer.IssueId, timer.Subject, timer.RunningSinceUtc.HasValue));
        }

        if (RunningTimer is null) IsTimerReminderVisible = IsQuitQuestionVisible = false;
        NotifyPrompt();
        TickTimers();
        foreach (var row in _rows.Values) row.NotifyTimer();
        OnPropertyChanged(nameof(HasActiveTimers));
    }

    /// <summary>Called once a second by the view: only the elapsed times change.</summary>
    public void TickTimers()
    {
        var now = UtcNow;
        if (IsTimerPromptVisible) OnPropertyChanged(nameof(PromptElapsedText));
        foreach (var item in ActiveTimers)
        {
            if (TimerFor(item.IssueId) is not { } timer) continue;
            item.ElapsedText = WorkTimers.Format(WorkTimers.Elapsed(timer, now));
            if (item.IsRunning && _rows.TryGetValue(item.IssueId, out var row)) row.NotifyElapsed();
        }
    }

    internal void ChangeTimers(Action<List<WorkTimerState>, DateTime> change)
    {
        var now = UtcNow;
        _appSettingsService.Update(settings => change(settings.WorkTimers, now));
        RefreshTimers();
    }

    /// <summary>Shows the booking form of a ticket with a timer, whether or not it is a favorite.</summary>
    public void SelectTimerTicket(int issueId)
    {
        ClearFocusedIssue();
        FavoriteFilterText = string.Empty;
        ReloadFavorites();
        if (FilteredFavoriteRows.FirstOrDefault(row => row.Ticket.Id == issueId) is { } selected) SelectedRow = selected;
    }

    /// <summary>A ticket with a timer stays bookable even when the ticket list no longer contains it.</summary>
    private static IssueDto TicketOf(WorkTimerState timer) => new()
    {
        Id = timer.IssueId,
        Subject = timer.Subject,
        Project = timer.ProjectId is { } projectId ? new() { Id = projectId, Name = timer.ProjectName ?? string.Empty } : null
    };
}
