namespace EasyRedmineTool.Core;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.Tickets;

using System.Globalization;

/// <summary>Rules for the work timers: one per ticket, at most one of them running.</summary>
public static class WorkTimers
{
    public const double MinimumBookableHours = 0.01;

    public static TimeSpan Elapsed(WorkTimerState timer, DateTime nowUtc)
    {
        var current = timer.RunningSinceUtc is { } since && nowUtc > since ? nowUtc - since : TimeSpan.Zero;
        return TimeSpan.FromSeconds(Math.Max(0, timer.AccumulatedSeconds)) + current;
    }

    /// <summary>Starts or resumes the timer of a ticket and pauses every other one.</summary>
    public static void Start(List<WorkTimerState> timers, IssueDto ticket, DateTime nowUtc)
    {
        foreach (var other in timers.Where(timer => timer.IssueId != ticket.Id)) Pause(other, nowUtc);

        var own = timers.FirstOrDefault(timer => timer.IssueId == ticket.Id);
        if (own is null)
        {
            own = new WorkTimerState
            {
                IssueId = ticket.Id, Subject = ticket.Subject,
                ProjectId = ticket.Project?.Id, ProjectName = ticket.Project?.Name
            };
            timers.Add(own);
        }

        own.RunningSinceUtc ??= nowUtc;
        own.AppClosedUtc = null;
    }

    public static void Pause(List<WorkTimerState> timers, int issueId, DateTime nowUtc)
    {
        if (timers.FirstOrDefault(timer => timer.IssueId == issueId) is { } timer) Pause(timer, nowUtc);
    }

    public static void MarkClosed(List<WorkTimerState> timers, DateTime nowUtc)
    {
        foreach (var timer in timers.Where(timer => timer.RunningSinceUtc.HasValue)) timer.AppClosedUtc = nowUtc;
    }

    public static void ClearClosed(List<WorkTimerState> timers)
    {
        foreach (var timer in timers) timer.AppClosedUtc = null;
    }

    public static void Discard(List<WorkTimerState> timers, int issueId) =>
        timers.RemoveAll(timer => timer.IssueId == issueId);

    /// <summary>
    /// Takes booked time off a timer. A paused timer with nothing left is removed; time measured after
    /// the hours were taken over stays.
    /// </summary>
    public static void Consume(List<WorkTimerState> timers, int issueId, TimeSpan booked, DateTime nowUtc)
    {
        if (timers.FirstOrDefault(timer => timer.IssueId == issueId) is not { } timer) return;
        var remaining = Elapsed(timer, nowUtc) - booked;
        timer.AccumulatedSeconds = Math.Max(0, remaining.TotalSeconds);
        if (timer.RunningSinceUtc is not null) timer.RunningSinceUtc = nowUtc;
        else if (timer.AccumulatedSeconds < 1) timers.Remove(timer);
    }

    /// <summary>Hours to book for a measured time, rounded to two decimals and never zero.</summary>
    public static double ToHours(TimeSpan elapsed) =>
        elapsed <= TimeSpan.Zero ? 0 : Math.Max(MinimumBookableHours, Math.Round(elapsed.TotalHours, 2, MidpointRounding.AwayFromZero));

    public static string Format(TimeSpan elapsed) => string.Create(CultureInfo.InvariantCulture,
        $"{(int)elapsed.TotalHours}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}");

    private static void Pause(WorkTimerState timer, DateTime nowUtc)
    {
        if (timer.RunningSinceUtc is null) return;
        timer.AccumulatedSeconds = Elapsed(timer, nowUtc).TotalSeconds;
        timer.RunningSinceUtc = null;
        timer.AppClosedUtc = null;
    }
}
