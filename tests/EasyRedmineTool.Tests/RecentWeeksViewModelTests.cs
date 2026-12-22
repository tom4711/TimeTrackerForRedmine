namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using Microsoft.Extensions.Logging.Abstractions;

public class RecentWeeksViewModelTests
{
    [Fact]
    public async Task Reload_without_api_key_does_not_request_entries()
    {
        UiLanguages.Use("de");
        using var context = TestContext.Create();
        var viewModel = new RecentWeeksViewModel(context.Settings, context.TimeEntries);

        await viewModel.ReloadAsync();

        Assert.Equal(0, context.TimeEntries.LoadCallCount);
        Assert.False(viewModel.HasLoadedData);
        Assert.Empty(viewModel.Weeks);
        Assert.Contains("API-Key fehlt", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task Reload_shows_this_week_against_the_target_and_the_five_previous_weeks()
    {
        UiLanguages.Use("de");
        using var context = TestContext.Create();
        context.Settings.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            WeeklyTargetHours = 40
        });

        var currentMonday = WeeklySummaryViewModel.MondayOf(DateTime.Today);
        context.TimeEntries.Entries =
        [
            Entry(currentMonday, 6),
            Entry(currentMonday.AddDays(-7), 40),
            Entry(currentMonday.AddDays(-14), 10)
        ];

        var viewModel = new RecentWeeksViewModel(context.Settings, context.TimeEntries);
        await viewModel.ReloadAsync();

        Assert.Equal(currentMonday.AddDays(-35), context.TimeEntries.LastFrom);
        Assert.Equal(currentMonday.AddDays(6), context.TimeEntries.LastTo);
        Assert.True(viewModel.HasLoadedData);
        Assert.Equal(string.Empty, viewModel.StatusMessage);
        Assert.Equal(40, viewModel.WeeklyTargetHours);
        Assert.Equal(6, viewModel.CurrentWeekHours);
        Assert.Equal("6 h", viewModel.CurrentWeekHoursDisplay);
        Assert.Contains("KW", viewModel.CurrentWeekTitle, StringComparison.Ordinal);
        Assert.Contains("noch 34 h", viewModel.CurrentWeekCaption, StringComparison.Ordinal);

        Assert.Equal(5, viewModel.Weeks.Count);
        Assert.Equal(40, viewModel.Weeks[0].Hours);
        Assert.False(viewModel.Weeks[0].IsBelowTarget);
        Assert.Equal(currentMonday.AddDays(-7), viewModel.Weeks[0].Monday);
        Assert.Equal(10, viewModel.Weeks[1].Hours);
        Assert.True(viewModel.Weeks[1].IsBelowTarget);
        Assert.Equal("10 h", viewModel.Weeks[1].HoursDisplay);
        Assert.All(viewModel.Weeks.Skip(2), week =>
        {
            Assert.Equal(0, week.Hours);
            Assert.True(week.IsBelowTarget);
        });

        context.Settings.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret",
            WeeklyTargetHours = 8
        });
        viewModel.RefreshTargets();

        Assert.Equal(8, viewModel.WeeklyTargetHours);
        Assert.Contains("noch 2 h", viewModel.CurrentWeekCaption, StringComparison.Ordinal);
        Assert.False(viewModel.Weeks[1].IsBelowTarget);
        Assert.True(viewModel.Weeks[2].IsBelowTarget);
    }

    [Fact]
    public async Task Reload_reports_a_failed_load_and_clears_the_weeks()
    {
        UiLanguages.Use("de");
        using var context = TestContext.Create();
        context.Settings.Save(new AppSettings
        {
            BaseUrl = "https://redmine.example/",
            ApiKey = "secret"
        });
        context.TimeEntries.Fail = true;
        var viewModel = new RecentWeeksViewModel(context.Settings, context.TimeEntries);

        await viewModel.ReloadAsync();

        Assert.False(viewModel.HasLoadedData);
        Assert.Empty(viewModel.Weeks);
        Assert.Contains("nicht erreichbar", viewModel.StatusMessage, StringComparison.Ordinal);
        Assert.False(viewModel.IsBusy);
    }

    private static TimeEntryDto Entry(DateTime day, double hours) => new()
    {
        Issue_Id = 1,
        Spent_On = RedmineDates.FormatSpentOn(day),
        Hours = hours
    };

    private sealed class TestContext : IDisposable
    {
        private readonly string _settingsPath;

        private TestContext(string settingsPath, AppSettingsService settings, RecordingTimeEntries timeEntries)
        {
            _settingsPath = settingsPath;
            Settings = settings;
            TimeEntries = timeEntries;
        }

        public AppSettingsService Settings { get; }
        public RecordingTimeEntries TimeEntries { get; }

        public static TestContext Create()
        {
            var settingsPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            var settings = new AppSettingsService(settingsPath, NullLogger<AppSettingsService>.Instance);
            return new TestContext(settingsPath, settings, new RecordingTimeEntries());
        }

        public void Dispose()
        {
            Settings.FlushAsync().GetAwaiter().GetResult();
            if (File.Exists(_settingsPath)) File.Delete(_settingsPath);
        }
    }

    private sealed class RecordingTimeEntries : ITimeEntryService
    {
        public int LoadCallCount { get; private set; }
        public DateTime LastFrom { get; private set; }
        public DateTime LastTo { get; private set; }
        public IReadOnlyList<TimeEntryDto> Entries { get; set; } = [];
        public bool Fail { get; set; }

        public Task<TimeEntryLoadResult> GetMyTimeEntriesAsync(
            string baseUrl, string apiKey, DateTime from, DateTime to, CancellationToken cancellationToken = default)
        {
            LoadCallCount++;
            LastFrom = from;
            LastTo = to;
            return Task.FromResult(Fail
                ? new TimeEntryLoadResult
                {
                    Success = false,
                    Localized = LocalizedMessage.FromKey(TextKeys.ConnectionError, "nicht erreichbar")
                }
                : new TimeEntryLoadResult { Success = true, Entries = Entries });
        }

        public Task<IReadOnlyList<TimeEntryActivityDto>> GetActivitiesAsync(
            string baseUrl, string apiKey, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeEntryActivityDto>>([]);

        public Task<IReadOnlyList<TimeEntryCustomFieldValueDto>> GetRecentCustomFieldValuesAsync(
            string baseUrl, string apiKey, int? issueId = null, int? projectId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeEntryCustomFieldValueDto>>([]);

        public Task<TimeEntryOperationResult> CreateTimeEntryAsync(
            string baseUrl, string apiKey, TimeEntryCreateRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryOperationResult { Success = true });

        public Task<TimeEntryOperationResult> UpdateTimeEntryAsync(
            string baseUrl, string apiKey, int timeEntryId, TimeEntryUpdateRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryOperationResult { Success = true });

        public Task<TimeEntryOperationResult> DeleteTimeEntryAsync(
            string baseUrl, string apiKey, int timeEntryId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeEntryOperationResult { Success = true });
    }
}
