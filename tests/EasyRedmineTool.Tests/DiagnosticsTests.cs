namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.ViewModels;

using Microsoft.Extensions.Logging;

public sealed class DiagnosticsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ert-log-" + Guid.NewGuid().ToString("N"));
    private readonly ILogger _previousLogger = ErrorLog.Logger;
    private readonly Action<string> _previousOpener = RedmineLinks.UrlOpener;

    public void Dispose()
    {
        ErrorLog.Logger = _previousLogger;
        RedmineLinks.UrlOpener = _previousOpener;
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Log_file_names_the_cause_but_never_the_exception_text()
    {
        using var provider = new FileLoggerProvider(_directory);
        var error = new InvalidOperationException("comment: secret text", new HttpRequestException("api-key-123"));

        provider.CreateLogger("App").LogError(error, "Startup failed for {IssueId}.", 7);

        var log = File.ReadAllText(Path.Combine(_directory, FileLoggerProvider.FileName));
        Assert.Contains("Startup failed for 7.", log, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException", log, StringComparison.Ordinal);
        Assert.Contains("System.Net.Http.HttpRequestException", log, StringComparison.Ordinal);
        Assert.DoesNotContain("secret text", log, StringComparison.Ordinal);
        Assert.DoesNotContain("api-key-123", log, StringComparison.Ordinal);
    }

    [Fact]
    public void Log_files_stay_below_the_size_limit()
    {
        using var provider = new FileLoggerProvider(_directory, maxFileBytes: 2_000);
        var logger = provider.CreateLogger("App");

        for (var i = 0; i < 200; i++) logger.Log(LogLevel.Information, default, i, null, (number, _) => $"Entry {number}");

        var files = new DirectoryInfo(_directory).GetFiles();
        Assert.Equal(2, files.Length);
        Assert.All(files, file => Assert.InRange(file.Length, 1, 2_000));
        Assert.Contains("Entry 199", File.ReadAllText(Path.Combine(_directory, FileLoggerProvider.FileName)), StringComparison.Ordinal);
    }

    [Fact]
    public void Logging_to_an_unusable_folder_does_not_throw()
    {
        File.WriteAllText(_directory, "a file, not a folder");
        try
        {
            using var provider = new FileLoggerProvider(_directory);
            provider.CreateLogger("App").LogInformation("Entry");
        }
        finally { File.Delete(_directory); }
    }

    [Fact]
    public async Task Errors_of_tasks_nobody_awaits_are_reported()
    {
        var log = new RecordingLogger();
        ErrorLog.Logger = log;
        var source = new TaskCompletionSource();

        source.Task.Forget();
        source.SetException(new InvalidOperationException());
        Task.FromCanceled(new CancellationToken(true)).Forget();
        await log.Written.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsType<InvalidOperationException>(Assert.Single(log.Errors));
    }

    [Fact]
    public void Unexpected_errors_are_shown_until_they_repeat_too_quickly()
    {
        ErrorLog.Logger = new RecordingLogger();
        var clock = new ManualClock();
        var guard = new UnexpectedErrorGuard(clock);

        Assert.True(guard.CanContinueAfter(new InvalidOperationException()));
        Assert.True(guard.CanContinueAfter(new InvalidOperationException()));
        Assert.True(guard.CanContinueAfter(new InvalidOperationException()));
        Assert.False(guard.CanContinueAfter(new InvalidOperationException()));

        clock.Now += TimeSpan.FromMinutes(1);
        Assert.True(guard.CanContinueAfter(new InvalidOperationException()));
        Assert.False(guard.CanContinueAfter(new InsufficientMemoryException()));
        Assert.Equal(6, ((RecordingLogger)ErrorLog.Logger).Errors.Count);
    }

    [Fact]
    public void A_missing_browser_shows_a_message_instead_of_crashing()
    {
        RedmineLinks.UrlOpener = _ => throw new System.ComponentModel.Win32Exception();
        var settings = new BookingLifecycleTests.MemorySettings();
        settings.Value.LastLoadedTicketIds = [42];

        using var times = new TimeEntriesViewModel(settings, new BookingLifecycleTests.ControlledTimeService());
        times.ReloadFavorites();
        times.SelectedRow!.OpenInBrowserCommand.Execute(null);
        Assert.Contains(UiText.Instance[TextKeys.LinkOpenFailed], times.SelectedRow.WarningMessage, StringComparison.Ordinal);

        var tickets = new TicketListViewModel(new TimeEntryServiceTests.RecordingTicketService(), settings);
        tickets.OpenTicketInBrowserCommand.Execute(tickets.Tickets[0]);
        Assert.Equal(UiText.Instance[TextKeys.LinkOpenFailed], tickets.StatusMessage);

        var about = new AboutViewModel();
        about.OpenGitHubCommand.Execute(null);
        Assert.True(about.OpenFailed);
        RedmineLinks.UrlOpener = _ => { };
        about.OpenGitHubCommand.Execute(null);
        Assert.False(about.OpenFailed);
    }

    [Fact]
    public void About_opens_the_log_folder_even_before_the_first_entry()
    {
        var opened = new List<string>();
        RedmineLinks.UrlOpener = opened.Add;
        var about = new AboutViewModel { LogDirectory = _directory };

        about.OpenLogFolderCommand.Execute(null);

        Assert.True(Directory.Exists(_directory));
        Assert.Equal([_directory], opened);
        Assert.False(about.OpenFailed);
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<Exception?> Errors { get; } = [];
        public TaskCompletionSource Written { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Errors.Add(exception);
            Written.TrySetResult();
        }
    }
}
