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
/// The five calendar weeks before the current one, each against the weekly target, for the phone's week tab.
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

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool hasLoadedData;

    [ObservableProperty]
    private double weeklyTargetHours = WorkTargets.DefaultWeeklyTargetHours;

    public RecentWeeksViewModel(IAppSettingsService appSettingsService, ITimeEntryService timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        WeeklyTargetHours = WorkTargets.NormalizeWeeklyTargetHours(appSettingsService.Load().WeeklyTargetHours);
    }

    public ObservableCollection<RecentWeekRowViewModel> Weeks { get; } = [];

    public string StatusMessage => _status.Render();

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
                currentMonday.AddDays(-1),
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
