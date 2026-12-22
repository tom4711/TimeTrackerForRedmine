namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;
using System.Globalization;

/// <summary>
/// The phone's weekly glance: this week against the weekly target, plus the five previous calendar weeks.
/// It does not load a quarter, draw a chart, or list tickets.
/// </summary>
public partial class RecentWeeksViewModel : ViewModelBase, IDisposable
{
    public const int PreviousWeekCount = 5;

    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private readonly List<WeekHours> _loaded = [];
    private CancellationTokenSource? _reloadCts;
    private LocalizedMessage _status;
    private int _currentWeekNumber;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentWeekHoursDisplay), nameof(CurrentWeekTitle), nameof(CurrentWeekCaption), nameof(CurrentWeekProgressValue))]
    private bool hasLoadedData;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WeeklyTargetLabel), nameof(CurrentWeekCaption), nameof(CurrentWeekProgressValue))]
    private double weeklyTargetHours = WorkTargets.DefaultWeeklyTargetHours;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentWeekHoursDisplay), nameof(CurrentWeekCaption), nameof(CurrentWeekProgressValue))]
    private double currentWeekHours;

    public RecentWeeksViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(appSettingsService.Load().WeeklyTargetHours);
    }

    public ObservableCollection<RecentWeekRowViewModel> Weeks { get; } = [];

    public string StatusMessage => _status.Render();

    public string CurrentWeekTitle => HasLoadedData
        ? UiText.Instance.Get(TextKeys.SummaryKpiThisWeekNumbered, UiText.Instance.Get(TextKeys.WeekLabel, _currentWeekNumber))
        : UiText.Instance[TextKeys.SummaryKpiThisWeek];

    public string CurrentWeekHoursDisplay => HasLoadedData ? UiFormats.Hours(CurrentWeekHours) : "–";

    public string CurrentWeekCaption
    {
        get
        {
            if (!HasLoadedData) return string.Empty;
            var remaining = WeeklyTargetHours - CurrentWeekHours;
            return (remaining > 0
                ? LocalizedMessage.FromKey(TextKeys.SummaryCaptionRemaining, remaining)
                : LocalizedMessage.FromKey(TextKeys.SummaryCaptionTargetReached, -remaining)).Render();
        }
    }

    public double CurrentWeekProgressValue => Math.Min(Math.Max(CurrentWeekHours, 0), WeeklyTargetHours);

    public string WeeklyTargetLabel => LocalizedMessage.FromKey(TextKeys.SummaryWeeklyTarget, WeeklyTargetHours).Render();

    public bool HasWeeks => Weeks.Count > 0;

    [RelayCommand]
    public async Task ReloadAsync()
    {
        CancelReload();
        var reloadCts = BeginReload();
        var cancellationToken = reloadCts.Token;

        var settings = _appSettingsService.Load();
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(settings.WeeklyTargetHours);
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.MobileWeekApiKeyMissing));
            ClearLoadedData();
            CompleteReload(reloadCts);
            return;
        }

        try
        {
            IsBusy = true;
            SetStatus(LocalizedMessage.FromKey(TextKeys.SummaryStatusLoading));

            var requestedIdentity = CurrentIdentity();
            var currentMonday = WeeklySummaryViewModel.MondayOf(DateTime.Today);
            var firstMonday = currentMonday.AddDays(-7 * PreviousWeekCount);
            var result = await _timeEntryService.GetMyTimeEntriesAsync(
                settings.BaseUrl,
                settings.ApiKey,
                firstMonday,
                currentMonday.AddDays(6),
                cancellationToken);

            if (cancellationToken.IsCancellationRequested || requestedIdentity != CurrentIdentity())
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
            for (var monday = firstMonday; monday <= currentMonday; monday = monday.AddDays(7))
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
        catch (OperationCanceledException)
        {
            // A newer reload superseded this request.
        }
        finally
        {
            CompleteReload(reloadCts);
        }
    }

    /// <summary>Re-reads the weekly target and updates the captions and below-target marks without another request.</summary>
    public void RefreshTargets()
    {
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(_appSettingsService.Load().WeeklyTargetHours);
        if (HasLoadedData) Rebuild();
    }

    public void ResetForConnectionChange()
    {
        CancelReload();
        ClearLoadedData();
        SetStatus(LocalizedMessage.None);
    }

    private void Rebuild()
    {
        var currentMonday = WeeklySummaryViewModel.MondayOf(DateTime.Today);
        var current = _loaded.LastOrDefault(week => week.Monday == currentMonday);
        _currentWeekNumber = current.Monday == currentMonday
            ? current.Week
            : ISOWeek.GetWeekOfYear(currentMonday);
        CurrentWeekHours = current.Monday == currentMonday ? current.Hours : 0;

        Weeks.Clear();
        foreach (var week in _loaded.Where(week => week.Monday < currentMonday).OrderByDescending(week => week.Monday))
        {
            Weeks.Add(new RecentWeekRowViewModel(week.Year, week.Week, week.Monday, week.Hours, WeeklyTargetHours));
        }

        OnPropertyChanged(nameof(HasWeeks));
        OnPropertyChanged(nameof(CurrentWeekTitle));
        OnPropertyChanged(nameof(CurrentWeekCaption));
        OnPropertyChanged(nameof(WeeklyTargetLabel));
    }

    private void ClearLoadedData()
    {
        _loaded.Clear();
        HasLoadedData = false;
        CurrentWeekHours = 0;
        Weeks.Clear();
        OnPropertyChanged(nameof(HasWeeks));
        OnPropertyChanged(nameof(CurrentWeekTitle));
        OnPropertyChanged(nameof(CurrentWeekCaption));
    }

    private string CurrentIdentity()
    {
        var settings = _appSettingsService.Load();
        return ConnectionIdentity.Get(settings.BaseUrl, settings.ApiKey);
    }

    private void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    private void CancelReload()
    {
        var reloadCts = _reloadCts;
        _reloadCts = null;
        if (reloadCts is not null)
        {
            IsBusy = false;
            reloadCts.Cancel();
            reloadCts.Dispose();
        }
    }

    private CancellationTokenSource BeginReload()
    {
        var reloadCts = new CancellationTokenSource();
        _reloadCts = reloadCts;
        return reloadCts;
    }

    private void CompleteReload(CancellationTokenSource reloadCts)
    {
        if (_reloadCts != reloadCts) return;
        IsBusy = false;
        _reloadCts = null;
    }

    public void Dispose()
    {
        CancelReload();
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
