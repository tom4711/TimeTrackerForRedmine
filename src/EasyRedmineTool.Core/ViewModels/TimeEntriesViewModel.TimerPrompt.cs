namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;

/// <summary>Questions about a running timer, so that a forgotten one does not quietly collect hours.</summary>
public partial class TimeEntriesViewModel
{
    /// <summary>An app that stayed in the background this long asks again when it comes back.</summary>
    internal static readonly TimeSpan LongAbsence = TimeSpan.FromHours(4);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTimerPromptVisible))]
    private bool isTimerReminderVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTimerPromptVisible))]
    private bool isQuitQuestionVisible;

    public bool IsTimerPromptVisible => IsTimerReminderVisible || IsQuitQuestionVisible;

    /// <summary>The user answered the question before quitting with "quit".</summary>
    public event EventHandler? QuitConfirmed;

    private WorkTimerState? RunningTimer => _timers.FirstOrDefault(timer => timer.RunningSinceUtc.HasValue);

    /// <summary>Quitting needs a question; not while the one from the start is still unanswered.</summary>
    public bool ShouldAskBeforeQuit => RunningTimer is not null && !IsTimerReminderVisible;

    public string PromptTicket => RunningTimer is { } timer ? $"#{timer.IssueId} {timer.Subject}" : string.Empty;

    public string PromptElapsedText => RunningTimer is { } timer
        ? WorkTimers.Format(WorkTimers.Elapsed(timer, UtcNow))
        : string.Empty;

    /// <summary>Only offered when the app was closed long enough ago for the two figures to differ.</summary>
    public bool CanStopAtClose => RunningTimer?.AppClosedUtc is { } closed && UtcNow - closed >= TimeSpan.FromMinutes(1);

    public string StopAtCloseLabel => RunningTimer is { AppClosedUtc: { } closed } timer
        ? UiText.Instance.Get(TextKeys.TimerPromptPauseAtClose, WorkTimers.Format(WorkTimers.Elapsed(timer, closed)))
        : string.Empty;

    /// <summary>Called once after the start.</summary>
    public void ShowTimerReminder()
    {
        if (RunningTimer is null) return;
        IsTimerReminderVisible = true;
        NotifyPrompt();
    }

    public void AskBeforeQuit()
    {
        if (!ShouldAskBeforeQuit) return;
        // Recorded right away: a system shutdown may end the app without an answer.
        MarkAppClosed();
        IsQuitQuestionVisible = true;
        NotifyPrompt();
    }

    /// <summary>Remembers when the app was left. An unanswered reminder keeps the earlier time.</summary>
    public void MarkAppClosed()
    {
        if (RunningTimer is null || IsTimerReminderVisible) return;
        ChangeTimers(WorkTimers.MarkClosed);
    }

    /// <summary>Back from the background (phone): ask only after a long absence.</summary>
    public void OnAppResumed()
    {
        TickTimers();
        if (IsTimerReminderVisible || RunningTimer is not { AppClosedUtc: { } closed }) return;
        if (UtcNow - closed >= LongAbsence) ShowTimerReminder();
        else ChangeTimers((timers, _) => WorkTimers.ClearClosed(timers));
    }

    [RelayCommand]
    private void KeepTimerRunning()
    {
        IsTimerReminderVisible = false;
        ChangeTimers((timers, _) => WorkTimers.ClearClosed(timers));
    }

    [RelayCommand]
    private void PauseReminderTimer() => AnswerReminder((timers, issueId, now) => WorkTimers.Pause(timers, issueId, now));

    [RelayCommand]
    private void PauseReminderTimerAtClose() => AnswerReminder((timers, issueId, now) =>
        WorkTimers.Pause(timers, issueId, timers.FirstOrDefault(timer => timer.IssueId == issueId)?.AppClosedUtc ?? now));

    [RelayCommand]
    private void DiscardReminderTimer() => AnswerReminder((timers, issueId, _) => WorkTimers.Discard(timers, issueId));

    [RelayCommand]
    private void PauseAndQuit()
    {
        if (RunningTimer is { } running) ChangeTimers((timers, now) => WorkTimers.Pause(timers, running.IssueId, now));
        KeepAndQuit();
    }

    [RelayCommand]
    private void KeepAndQuit()
    {
        IsQuitQuestionVisible = false;
        QuitConfirmed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void CancelQuit()
    {
        IsQuitQuestionVisible = false;
        ChangeTimers((timers, _) => WorkTimers.ClearClosed(timers));
    }

    private void AnswerReminder(Func<IReadOnlyList<WorkTimerState>, int, DateTime, IReadOnlyList<WorkTimerState>> answer)
    {
        var running = RunningTimer;
        IsTimerReminderVisible = false;
        if (running is not null) ChangeTimers((timers, now) => answer(timers, running.IssueId, now));
    }

    private void NotifyPrompt()
    {
        OnPropertyChanged(nameof(PromptTicket));
        OnPropertyChanged(nameof(PromptElapsedText));
        OnPropertyChanged(nameof(CanStopAtClose));
        OnPropertyChanged(nameof(StopAtCloseLabel));
    }
}
