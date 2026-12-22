namespace EasyRedmineTool.Core.Configuration;

/// <summary>
/// A local work timer of one ticket (Redmine has no timer API). Stored as timestamps, so a running timer
/// keeps counting while the app is closed or suspended.
/// </summary>
public sealed class WorkTimerState
{
    public int IssueId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public int? ProjectId { get; set; }
    public string? ProjectName { get; set; }

    /// <summary>Time of earlier, finished stretches.</summary>
    public double AccumulatedSeconds { get; set; }

    /// <summary>Start of the current stretch; null while paused.</summary>
    public DateTime? RunningSinceUtc { get; set; }

    /// <summary>When the app was last left while this timer ran; offered as the stop time if it was forgotten.</summary>
    public DateTime? AppClosedUtc { get; set; }
}
