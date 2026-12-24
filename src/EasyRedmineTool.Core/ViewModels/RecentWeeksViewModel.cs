namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;
using System.Globalization;

/// <summary>
/// The five calendar weeks before the current one, each against the weekly target, for the phone's week tab.
/// It does not load a quarter, draw a chart, or list tickets.
/// </summary>
public partial class RecentWeeksViewModel : ViewModelBase, IDisposable
{
    public const int PreviousWeekCount = 5;

    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private readonly TimeProvider _clock;
    private readonly List<WeekHours> _loaded = [];
    private readonly LatestOperation _reload;
    private LocalizedMessage _status;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool hasLoadedData;

    [ObservableProperty]
    private double weeklyTargetHours = WorkTargets.DefaultWeeklyTargetHours;

    public RecentWeeksViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService, TimeProvider? clock = null)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _clock = clock ?? TimeProvider.System;
        _reload = new(appSettingsService.Connection, busy => IsBusy = busy);
        appSettingsService.Connection.Changed += OnConnectionChanged;
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(appSettingsService.Load().WeeklyTargetHours);
    }

    public ObservableCollection<RecentWeekRowViewModel> Weeks { get; } = [];

    public string StatusMessage => _status.Render();

    public bool HasWeeks => Weeks.Count > 0;

    [RelayCommand]
    public async Task ReloadAsync()
    {
        var settings = _appSettingsService.Load();
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(settings.WeeklyTargetHours);
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.MobileWeekApiKeyMissing));
            _reload.Cancel();
            ClearLoadedData();
            return;
        }

        using var operation = _reload.Start();
        try
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SummaryStatusLoading));

            var currentMonday = WorkCalendar.MondayOf(_clock.Today());
            var firstMonday = currentMonday.AddDays(-7 * PreviousWeekCount);
            var result = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.GetConnection(),
                firstMonday,
                currentMonday.AddDays(-1),
                operation.Token);

            if (!operation.IsCurrent)
            {
                return;
            }

            if (!result.Success)
            {
                SetStatus(result.Localized);
                ClearLoadedData();
                return;
            }

            var grouped = WeeklySummaryBuilder.Build(result.Entries, settings.CachedTickets.ToDictionary(ticket => ticket.Id, ticket => ticket.Subject));
            var byWeek = grouped.ToDictionary(row => (row.Year, row.Week), row => row.Hours);

            _loaded.Clear();
            for (var monday = firstMonday; monday < currentMonday; monday = monday.AddDays(7))
            {
                var year = ISOWeek.GetYear(monday);
                var week = ISOWeek.GetWeekOfYear(monday);
                byWeek.TryGetValue((year, week), out var hours);
                _loaded.Add(new WeekHours(year, week, monday, hours));
            }

            HasLoadedData = true;
            Rebuild();
            SetStatus(LocalizedMessage.None);
        }
        catch (OperationCanceledException) when (!operation.IsCurrent)
        {
            // A newer reload superseded this request.
        }
    }

    /// <summary>Re-reads the weekly target and updates the captions and below-target marks without another request.</summary>
    public void RefreshTargets()
    {
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(_appSettingsService.Load().WeeklyTargetHours);
        if (HasLoadedData) Rebuild();
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        _reload.Cancel();
        ClearLoadedData();
        SetStatus(LocalizedMessage.None);
    }

    private void Rebuild()
    {
        Weeks.Clear();
        foreach (var week in _loaded.OrderByDescending(week => week.Monday))
        {
            Weeks.Add(new RecentWeekRowViewModel(week.Year, week.Week, week.Monday, week.Hours, WeeklyTargetHours));
        }

        OnPropertyChanged(nameof(HasWeeks));
    }

    private void ClearLoadedData()
    {
        _loaded.Clear();
        HasLoadedData = false;
        Weeks.Clear();
        OnPropertyChanged(nameof(HasWeeks));
    }

    private void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    public void Dispose()
    {
        _appSettingsService.Connection.Changed -= OnConnectionChanged;
        _reload.Dispose();
        GC.SuppressFinalize(this);
    }

    private readonly record struct WeekHours(int Year, int Week, DateTime Monday, double Hours);
}

public partial class RecentWeekRowViewModel : ViewModelBase
{
    public RecentWeekRowViewModel(int year, int week, DateTime monday, double hours, double weeklyTarget)
    {
        Year = year;
        Week = week;
        Monday = monday;
        Hours = hours;
        IsBelowTarget = hours < weeklyTarget;
        ProgressValue = Math.Min(Math.Max(hours, 0), weeklyTarget);
        ProgressMaximum = weeklyTarget;
    }

    public int Year { get; }
    public int Week { get; }
    public DateTime Monday { get; }
    public double Hours { get; }
    public bool IsBelowTarget { get; }
    public double ProgressValue { get; }
    public double ProgressMaximum { get; }

    public string Label => UiText.Instance.Get(TextKeys.WeekLabel, Week);
    public string HoursDisplay => UiFormats.Hours(Hours);
    public string BelowTargetLabel => UiText.Instance[TextKeys.MobileWeekBelowTarget];
}
