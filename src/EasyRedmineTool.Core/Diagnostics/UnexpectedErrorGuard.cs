namespace EasyRedmineTool.Core.Diagnostics;

/// <summary>Decides whether the app can go on after an error that reached the UI thread's last handler.</summary>
public sealed class UnexpectedErrorGuard(TimeProvider? clock = null)
{
    private const int MaxErrorsInWindow = 3;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Queue<DateTimeOffset> _recent = new();

    /// <summary>Logs the error. False for errors that cannot be survived or that keep repeating, such as a broken layout.</summary>
    public bool CanContinueAfter(Exception error)
    {
        ErrorLog.Report(error, "UI thread");
        var now = _clock.GetUtcNow();
        while (_recent.TryPeek(out var oldest) && now - oldest > Window)
        {
            _recent.Dequeue();
        }

        _recent.Enqueue(now);
        return error is not OutOfMemoryException && _recent.Count <= MaxErrorsInWindow;
    }
}
