namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

/// <summary>
/// The work timers: the stored state, the list outside the booking form, and the questions about a running timer,
/// so that a forgotten one does not quietly collect hours.
/// </summary>
public partial class WorkTimerCoordinator : ViewModelBase
{
    private readonly IAppSettingsService _settings;
    private readonly TimeProvider _clock;
    private IReadOnlyList<WorkTimerState> _timers = [];

    public WorkTimerCoordinator(IAppSettingsService settings, TimeProvider clock)
    {
        _settings = settings;
        _clock = clock;
        Refresh();
    }

    /// <summary>A timer was started, stopped or removed.</summary>
    public event EventHandler? Changed;

    public ObservableCollection<ActiveTimerViewModel> ActiveTimers { get; } = [];

    public bool HasActiveTimers => ActiveTimers.Count > 0;

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    public bool IsRunning(int issueId) => For(issueId)?.RunningSinceUtc is not null;

    /// <summary>Null when the ticket has no timer.</summary>
    public TimeSpan? ElapsedFor(int issueId) => For(issueId) is { } timer ? WorkTimers.Elapsed(timer, Now) : null;

    private WorkTimerState? For(int issueId) => _timers.FirstOrDefault(timer => timer.IssueId == issueId);

    /// <summary>Reads the stored timers again and updates everything that shows them.</summary>
    public void Refresh()
    {
        _timers = _settings.Load().WorkTimers;
        ActiveTimers.Clear();
        foreach (var timer in _timers.OrderByDescending(timer => timer.RunningSinceUtc.HasValue))
        {
            ActiveTimers.Add(new ActiveTimerViewModel(timer.IssueId, timer.Subject, timer.RunningSinceUtc.HasValue));
        }

        if (RunningTimer is null) IsTimerReminderVisible = IsQuitQuestionVisible = false;
        NotifyPrompt();
        Tick();
        OnPropertyChanged(nameof(HasActiveTimers));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Updates the elapsed times.</summary>
    public void Tick()
    {
        if (IsTimerPromptVisible) OnPropertyChanged(nameof(PromptElapsedText));
        foreach (var item in ActiveTimers)
        {
            if (ElapsedFor(item.IssueId) is { } elapsed) item.ElapsedText = WorkTimers.Format(elapsed);
        }
    }

    public void Change(Func<IReadOnlyList<WorkTimerState>, DateTime, IReadOnlyList<WorkTimerState>> change)
    {
        var now = Now;
        _settings.Update(settings => settings with { WorkTimers = change(settings.WorkTimers, now) });
        Refresh();
    }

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
        ? WorkTimers.Format(WorkTimers.Elapsed(timer, Now))
        : string.Empty;

    /// <summary>Only offered when the app was closed long enough ago for the two figures to differ.</summary>
    public bool CanStopAtClose => RunningTimer?.AppClosedUtc is { } closed && Now - closed >= TimeSpan.FromMinutes(1);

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
        Change(WorkTimers.MarkClosed);
    }

    /// <summary>Back from the background (phone): ask only after a long absence.</summary>
    public void OnAppResumed()
    {
        Tick();
        if (IsTimerReminderVisible || RunningTimer is not { AppClosedUtc: { } closed }) return;
        if (Now - closed >= LongAbsence) ShowTimerReminder();
        else Change((timers, _) => WorkTimers.ClearClosed(timers));
    }

    [RelayCommand]
    private void KeepTimerRunning()
    {
        IsTimerReminderVisible = false;
        Change((timers, _) => WorkTimers.ClearClosed(timers));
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
        if (RunningTimer is { } running) Change((timers, now) => WorkTimers.Pause(timers, running.IssueId, now));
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
        Change((timers, _) => WorkTimers.ClearClosed(timers));
    }

    private void AnswerReminder(Func<IReadOnlyList<WorkTimerState>, int, DateTime, IReadOnlyList<WorkTimerState>> answer)
    {
        var running = RunningTimer;
        IsTimerReminderVisible = false;
        if (running is not null) Change((timers, now) => answer(timers, running.IssueId, now));
    }

    private void NotifyPrompt()
    {
        OnPropertyChanged(nameof(PromptTicket));
        OnPropertyChanged(nameof(PromptElapsedText));
        OnPropertyChanged(nameof(CanStopAtClose));
        OnPropertyChanged(nameof(StopAtCloseLabel));
    }
}
