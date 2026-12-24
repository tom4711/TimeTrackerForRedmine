namespace EasyRedmineTool.Core.Configuration;

/// <summary>
/// A local work timer of one ticket (Redmine has no timer API). Stored as timestamps, so a running timer
/// keeps counting while the app is closed or suspended.
/// </summary>
public sealed record WorkTimerState
{
    public int IssueId { get; init; }
    public string Subject { get; init => field = value ?? string.Empty; } = string.Empty;
    public int? ProjectId { get; init; }
    public string? ProjectName { get; init; }

    /// <summary>Time of earlier, finished stretches.</summary>
    public double AccumulatedSeconds { get; init; }

    /// <summary>Start of the current stretch; null while paused.</summary>
    public DateTime? RunningSinceUtc { get; init; }

    /// <summary>When the app was last left while this timer ran; offered as the stop time if it was forgotten.</summary>
    public DateTime? AppClosedUtc { get; init; }
}
