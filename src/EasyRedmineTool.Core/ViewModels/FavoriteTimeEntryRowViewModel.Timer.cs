namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;

public partial class FavoriteTimeEntryRowViewModel
{
    /// <summary>Measured time currently written into the hours field; taken off the timer once booked.</summary>
    private TimeSpan _takenTimerTime;

    [ObservableProperty]
    private bool isTimerDiscardConfirmationVisible;

    public bool HasTimer => _parent.TimerFor(Ticket.Id) is not null;
    public bool IsTimerRunning => _parent.TimerFor(Ticket.Id)?.RunningSinceUtc is not null;
    public bool IsTimerPaused => HasTimer && !IsTimerRunning;

    public string TimerElapsedText => _parent.TimerFor(Ticket.Id) is { } timer
        ? WorkTimers.Format(WorkTimers.Elapsed(timer, _parent.UtcNow))
        : string.Empty;

    internal void NotifyElapsed() => OnPropertyChanged(nameof(TimerElapsedText));

    internal void NotifyTimer()
    {
        if (!HasTimer)
        {
            _takenTimerTime = TimeSpan.Zero;
            IsTimerDiscardConfirmationVisible = false;
        }

        OnPropertyChanged(nameof(HasTimer));
        OnPropertyChanged(nameof(IsTimerRunning));
        OnPropertyChanged(nameof(IsTimerPaused));
        OnPropertyChanged(nameof(TimerElapsedText));
    }

    [RelayCommand]
    private void StartTimer()
    {
        if (IsCurrentConnection) _parent.ChangeTimers((timers, now) => WorkTimers.Start(timers, Ticket, now));
    }

    [RelayCommand]
    private void PauseTimer()
    {
        if (IsCurrentConnection) _parent.ChangeTimers((timers, now) => WorkTimers.Pause(timers, Ticket.Id, now));
    }

    /// <summary>Stops the timer and writes its time into the hours field; the timer goes away once that is booked.</summary>
    [RelayCommand]
    private void TakeOverTimer()
    {
        if (!IsCurrentConnection) return;
        PauseTimer();
        if (_parent.TimerFor(Ticket.Id) is not { } timer) return;
        var elapsed = WorkTimers.Elapsed(timer, _parent.UtcNow);
        if (elapsed <= TimeSpan.Zero) return;
        _takenTimerTime = elapsed;
        Hours = UiFormats.HoursInput(WorkTimers.ToHours(elapsed));
    }

    [RelayCommand]
    private void RequestDiscardTimer() => IsTimerDiscardConfirmationVisible = true;

    [RelayCommand]
    private void CancelDiscardTimer() => IsTimerDiscardConfirmationVisible = false;

    [RelayCommand]
    private void DiscardTimer()
    {
        IsTimerDiscardConfirmationVisible = false;
        if (IsCurrentConnection) _parent.ChangeTimers((timers, _) => WorkTimers.Discard(timers, Ticket.Id));
    }

    private void ConsumeTakenTimerTime(TimeSpan taken)
    {
        if (taken <= TimeSpan.Zero) return;
        _takenTimerTime = TimeSpan.Zero;
        _parent.ChangeTimers((timers, now) => WorkTimers.Consume(timers, Ticket.Id, taken, now));
    }
}
