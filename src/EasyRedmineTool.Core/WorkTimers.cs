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
    public static IReadOnlyList<WorkTimerState> Start(IReadOnlyList<WorkTimerState> timers, IssueDto ticket, DateTime nowUtc)
    {
        var known = timers.Any(timer => timer.IssueId == ticket.Id)
            ? timers
            : timers.Append(new WorkTimerState
            {
                IssueId = ticket.Id, Subject = ticket.Subject,
                ProjectId = ticket.Project?.Id, ProjectName = ticket.Project?.Name
            });
        return
        [
            .. known.Select(timer => timer.IssueId == ticket.Id
                ? timer with { RunningSinceUtc = timer.RunningSinceUtc ?? nowUtc, AppClosedUtc = null }
                : Pause(timer, nowUtc))
        ];
    }

    public static IReadOnlyList<WorkTimerState> Pause(IReadOnlyList<WorkTimerState> timers, int issueId, DateTime nowUtc) =>
        [.. timers.Select(timer => timer.IssueId == issueId ? Pause(timer, nowUtc) : timer)];

    public static IReadOnlyList<WorkTimerState> MarkClosed(IReadOnlyList<WorkTimerState> timers, DateTime nowUtc) =>
        [.. timers.Select(timer => timer.RunningSinceUtc.HasValue ? timer with { AppClosedUtc = nowUtc } : timer)];

    public static IReadOnlyList<WorkTimerState> ClearClosed(IReadOnlyList<WorkTimerState> timers) =>
        [.. timers.Select(timer => timer with { AppClosedUtc = null })];

    public static IReadOnlyList<WorkTimerState> Discard(IReadOnlyList<WorkTimerState> timers, int issueId) =>
        [.. timers.Where(timer => timer.IssueId != issueId)];

    /// <summary>
    /// Takes booked time off a timer. A paused timer with nothing left is removed; time measured after
    /// the hours were taken over stays.
    /// </summary>
    public static IReadOnlyList<WorkTimerState> Consume(IReadOnlyList<WorkTimerState> timers, int issueId, TimeSpan booked, DateTime nowUtc) =>
    [
        .. timers
            .Select(timer => timer.IssueId != issueId ? timer : timer with
            {
                AccumulatedSeconds = Math.Max(0, (Elapsed(timer, nowUtc) - booked).TotalSeconds),
                RunningSinceUtc = timer.RunningSinceUtc is null ? null : nowUtc
            })
            .Where(timer => timer.IssueId != issueId || timer.RunningSinceUtc is not null || timer.AccumulatedSeconds >= 1)
    ];

    /// <summary>Hours to book for a measured time, rounded to two decimals and never zero.</summary>
    public static double ToHours(TimeSpan elapsed) =>
        elapsed <= TimeSpan.Zero ? 0 : Math.Max(MinimumBookableHours, Math.Round(elapsed.TotalHours, 2, MidpointRounding.AwayFromZero));

    public static string Format(TimeSpan elapsed) => string.Create(CultureInfo.InvariantCulture,
        $"{(int)elapsed.TotalHours}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}");

    private static WorkTimerState Pause(WorkTimerState timer, DateTime nowUtc) => timer.RunningSinceUtc is null
        ? timer
        : timer with { AccumulatedSeconds = Elapsed(timer, nowUtc).TotalSeconds, RunningSinceUtc = null, AppClosedUtc = null };
}
