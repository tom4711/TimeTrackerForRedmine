namespace EasyRedmineTool.Core.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Runtime.CompilerServices;

/// <summary>Records errors in places that have no logger of their own; each app head sets the logger at startup.</summary>
public static class ErrorLog
{
    public static ILogger Logger { get; set; } = NullLogger.Instance;

    public static void Report(Exception error, [CallerMemberName] string source = "") =>
        Logger.LogError(error, "Unexpected error in {Source}.", source);

    /// <summary>Records errors that no other handler sees, including the one that ends the process.</summary>
    public static void RegisterProcessHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) Report(error, "Process");
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Report(e.Exception, "Task");
            e.SetObserved();
        };
    }

    /// <summary>Lets a task run without awaiting it, but keeps its errors visible.</summary>
    public static async void Forget(this Task task, [CallerMemberName] string source = "")
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Superseded or no longer needed.
        }
        catch (Exception ex)
        {
            Report(ex, source);
        }
    }
}
