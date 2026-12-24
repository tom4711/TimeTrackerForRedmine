namespace EasyRedmineTool.Core.Diagnostics;

using Microsoft.Extensions.Logging;

using System.Globalization;
using System.Text;

/// <summary>
/// Writes log entries to one file and keeps the previous one, each limited in size.
/// Exceptions appear with type and stack trace only, because their messages can quote server answers and user input.
/// </summary>
public sealed class FileLoggerProvider(string directory, long maxFileBytes = FileLoggerProvider.DefaultMaxFileBytes) : ILoggerProvider
{
    public const string FileName = "app.log";
    public const string PreviousFileName = "app.previous.log";
    private const long DefaultMaxFileBytes = 1024 * 1024;

    private readonly object _sync = new();
    private readonly string _path = Path.Combine(directory, FileName);

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        // Every entry is written completely before Write returns.
    }

    private void Write(string entry)
    {
        try
        {
            var bytes = Encoding.UTF8.GetBytes(entry);
            lock (_sync)
            {
                Directory.CreateDirectory(directory);
                var file = new FileInfo(_path);
                if (file.Exists && file.Length + bytes.Length > maxFileBytes)
                {
                    file.MoveTo(Path.Combine(directory, PreviousFileName), overwrite: true);
                }

                // ReadWrite: a second running instance or an open viewer must not block logging.
                using var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                stream.Write(bytes);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A missing log entry must never disturb the app.
        }
    }

    private static void AppendException(StringBuilder text, Exception error)
    {
        for (var current = error; current is not null; current = current.InnerException)
        {
            text.Append("  ")
                .Append(ReferenceEquals(current, error) ? string.Empty : "caused by ")
                .Append(current.GetType().FullName)
                .Append(CultureInfo.InvariantCulture, $" (0x{current.HResult:X8})")
                .AppendLine();
            if (current.StackTrace is { } stackTrace)
            {
                text.AppendLine(stackTrace);
            }
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var text = new StringBuilder()
                .Append(TimeProvider.System.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture))
                .Append(CultureInfo.InvariantCulture, $" [{logLevel}] {category}: ")
                .AppendLine(formatter(state, null));
            if (exception is not null)
            {
                AppendException(text, exception);
            }

            provider.Write(text.ToString());
        }
    }
}
