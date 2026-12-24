namespace EasyRedmineTool.Mobile.ViewModels;

using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;

using System.ComponentModel;

public enum MobileTab
{
    Book,
    Today,
    Week,
    Tickets,
    Settings
}

/// <summary>
/// Phone navigation: a bottom tab bar plus one pushed page (the booking form for a ticket).
/// All business logic stays in the shared Core view models.
/// </summary>
public partial class MobileShellViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly LatestOperation _detailForm = new();
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBookTab), nameof(IsTodayTab), nameof(IsWeekTab), nameof(IsTicketsTab), nameof(IsSettingsTab), nameof(PageTitle))]
    private MobileTab selectedTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(IsListPageVisible))]
    private bool isDetailOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPersistenceWarning))]
    private string persistenceWarning = string.Empty;

    /// <summary>An error nobody expected; the app goes on, but the last action may not have finished.</summary>
    [ObservableProperty]
    private bool hasUnexpectedError;

    [ObservableProperty]
    private double dailyTargetHours = WorkTargets.DailyTargetHours(WorkTargets.DefaultWeeklyTargetHours);

    public MobileShellViewModel(
        SettingsViewModel settingsViewModel,
        TicketListViewModel ticketListViewModel,
        TimeEntriesViewModel timeEntriesViewModel,
        WeekOverviewViewModel weekOverviewViewModel,
        RecentWeeksViewModel recentWeeksViewModel,
        IAppSettingsService appSettingsService)
    {
        Settings = settingsViewModel;
        Tickets = ticketListViewModel;
        TimeEntries = timeEntriesViewModel;
        Week = weekOverviewViewModel;
        RecentWeeks = recentWeeksViewModel;
        _appSettingsService = appSettingsService;

        PersistenceWarning = _appSettingsService.LastPersistenceError?.Render() ?? string.Empty;
        _appSettingsService.PersistenceFailed += OnPersistenceFailed;
        _appSettingsService.PersistenceSucceeded += OnPersistenceSucceeded;
        Settings.SettingsSaved += OnSettingsSaved;
        Settings.DemoStarted += OnDemoStarted;
        Settings.WorkPreferencesChanged += OnWorkPreferencesChanged;
        Tickets.BookTicketRequested += OnBookTicketRequested;
        TimeEntries.TodayEntries.PropertyChanged += OnTodayEntriesPropertyChanged;

        RefreshDailyTarget();
        ShowInitialTab();
        TimeEntries.Timers.ShowTimerReminder();
    }

    public SettingsViewModel Settings { get; }
    public TicketListViewModel Tickets { get; }
    public TimeEntriesViewModel TimeEntries { get; }
    public WeekOverviewViewModel Week { get; }
    public RecentWeeksViewModel RecentWeeks { get; }

    public bool IsBookTab => SelectedTab == MobileTab.Book;
    public bool IsTodayTab => SelectedTab == MobileTab.Today;
    public bool IsWeekTab => SelectedTab == MobileTab.Week;
    public bool IsTicketsTab => SelectedTab == MobileTab.Tickets;
    public bool IsSettingsTab => SelectedTab == MobileTab.Settings;
    public bool IsListPageVisible => !IsDetailOpen;
    public bool HasPersistenceWarning => !string.IsNullOrWhiteSpace(PersistenceWarning);

    public string PageTitle => IsDetailOpen ? UiText.Instance[TextKeys.ShellNavBookTime] : SelectedTab switch
    {
        MobileTab.Book => UiText.Instance[TextKeys.ShellTabBook],
        MobileTab.Today => UiText.Instance[TextKeys.ShellTabToday],
        MobileTab.Week => UiText.Instance[TextKeys.ShellTabWeek],
        MobileTab.Tickets => UiText.Instance[TextKeys.ShellNavTickets],
        _ => UiText.Instance[TextKeys.ShellNavSettings]
    };

    public string TodayProgressLabel =>
        UiText.Instance.Get(
            TextKeys.ShellProgressLabel,
            UiFormats.Hours(TimeEntries.TodayEntries.BookedHours),
            UiFormats.Hours(DailyTargetHours));

    public double TodayProgressValue => Math.Min(TimeEntries.TodayEntries.BookedHours, DailyTargetHours);

    public string TodayProgressSummary
    {
        get
        {
            var remaining = DailyTargetHours - TimeEntries.TodayEntries.BookedHours;
            var entries = TimeEntries.TodayEntries.Summary;
            return remaining > 0
                ? UiText.Instance.Get(TextKeys.ShellProgressRemaining, entries, UiFormats.Hours(Math.Round(remaining, 2)))
                : UiText.Instance.Get(TextKeys.ShellProgressReached, entries);
        }
    }

    [RelayCommand]
    private void DismissUnexpectedError() => HasUnexpectedError = false;

    [RelayCommand]
    private void ShowBook()
    {
        CloseDetail();
        TimeEntries.ClearFocusedIssue();
        TimeEntries.ReloadFavorites();
        TimeEntries.TodayEntries.ReloadAsync().Forget();
        SelectedTab = MobileTab.Book;
    }

    [RelayCommand]
    private void ShowToday()
    {
        CloseDetail();
        TimeEntries.TodayEntries.ReloadAsync().Forget();
        SelectedTab = MobileTab.Today;
    }

    [RelayCommand]
    private void ShowWeek()
    {
        CloseDetail();
        SelectedTab = MobileTab.Week;
        Week.ShowCurrentWeekAsync().Forget();
        RecentWeeks.ReloadAsync().Forget();
    }

    [RelayCommand]
    private void RefreshWeek()
    {
        Week.ReloadAsync().Forget();
        RecentWeeks.ReloadAsync().Forget();
    }

    [RelayCommand]
    private void ShowTickets()
    {
        CloseDetail();
        Tickets.ReloadSettings();
        SelectedTab = MobileTab.Tickets;
    }

    [RelayCommand]
    private void ShowSettings()
    {
        CloseDetail();
        Settings.PrepareView();
        SelectedTab = MobileTab.Settings;
    }

    [RelayCommand]
    private void OpenTimer(int issueId)
    {
        CloseDetail();
        TimeEntries.SelectTimerTicket(issueId);
        TimeEntries.TodayEntries.ReloadAsync().Forget();
        if (TimeEntries.FilteredFavoriteRows.FirstOrDefault(row => row.Ticket.Id == issueId) is { } row) OpenRow(row);
    }

    [RelayCommand]
    private void OpenRow(FavoriteTimeEntryRowViewModel? row)
    {
        if (row is null) return;
        _detailForm.Cancel();
        TimeEntries.SelectedRow = row;
        LoadDetailFormAsync(row).Forget();
        SelectedTab = MobileTab.Book;
        IsDetailOpen = true;
    }

    private async Task LoadDetailFormAsync(FavoriteTimeEntryRowViewModel row)
    {
        using var operation = _detailForm.Start();
        await row.EnsureFormLoadedAsync(operation.Token);
    }

    [RelayCommand]
    private void CloseDetail()
    {
        _detailForm.Cancel();
        IsDetailOpen = false;
    }

    /// <summary>Called when the app returns to the foreground: "today" may have changed meanwhile.</summary>
    public void OnResumed()
    {
        TimeEntries.OnAppResumed();
        TimeEntries.TodayEntries.ReloadAsync().Forget();
        if (IsWeekTab) RefreshWeek();
    }

    /// <summary>Called when the app goes to the background.</summary>
    public void OnSuspended() => TimeEntries.Timers.MarkAppClosed();

    private void ShowInitialTab()
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            ShowSettings();
            return;
        }

        var favorites = settings.FavoriteTicketIds.ToHashSet();
        if (settings.CachedTickets.Any(ticket => favorites.Contains(ticket.Id)))
        {
            ShowBook();
            return;
        }

        ShowTickets();
        TimeEntries.TodayEntries.ReloadAsync().Forget();
    }

    private void OnBookTicketRequested(object? sender, int issueId)
    {
        TimeEntries.PrepareForIssue(issueId);
        TimeEntries.TodayEntries.ReloadAsync().Forget();
        var row = TimeEntries.FilteredFavoriteRows.FirstOrDefault(item => item.Ticket.Id == issueId);
        if (row is null)
        {
            SelectedTab = MobileTab.Book;
            return;
        }

        OpenRow(row);
    }

    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        PersistenceWarning = _appSettingsService.LastPersistenceError?.Render() ?? string.Empty;
        TimeEntries.ClearFocusedIssue();
        TimeEntries.ReloadFavorites();
        TimeEntries.TodayEntries.ReloadAsync().Forget();
        if (IsWeekTab) RefreshWeek();
    }

    private void OnDemoStarted(object? sender, EventArgs e)
    {
        ShowTickets();
        Tickets.LoadTicketsCommand.ExecuteAsync(null).Forget();
    }

    private void OnWorkPreferencesChanged(object? sender, EventArgs e)
    {
        RefreshDailyTarget();
        Week.RefreshLocalized();
        RecentWeeks.RefreshTargets();
    }

    private void RefreshDailyTarget() =>
        DailyTargetHours = WorkTargets.DailyTargetHours(_appSettingsService.Load().WeeklyTargetHours);

    partial void OnDailyTargetHoursChanged(double value) => NotifyTodayProgress();

    private void OnTodayEntriesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TodayEntriesViewModel.BookedHours)
            or nameof(TodayEntriesViewModel.Summary))
        {
            NotifyTodayProgress();
        }
    }

    private void NotifyTodayProgress()
    {
        OnPropertyChanged(nameof(TodayProgressLabel));
        OnPropertyChanged(nameof(TodayProgressValue));
        OnPropertyChanged(nameof(TodayProgressSummary));
    }

    private void OnPersistenceFailed(object? sender, PersistenceFailedEventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && _appSettingsService.LastPersistenceError is not null) PersistenceWarning = e.Message.Render();
        });

    private void OnPersistenceSucceeded(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed && _appSettingsService.LastPersistenceError is null) PersistenceWarning = string.Empty;
        });

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _detailForm.Dispose();
        _appSettingsService.PersistenceFailed -= OnPersistenceFailed;
        _appSettingsService.PersistenceSucceeded -= OnPersistenceSucceeded;
        Settings.SettingsSaved -= OnSettingsSaved;
        Settings.DemoStarted -= OnDemoStarted;
        Settings.WorkPreferencesChanged -= OnWorkPreferencesChanged;
        Tickets.BookTicketRequested -= OnBookTicketRequested;
        TimeEntries.TodayEntries.PropertyChanged -= OnTodayEntriesPropertyChanged;
        Settings.Dispose();
        Tickets.Dispose();
        TimeEntries.Dispose();
        Week.Dispose();
        RecentWeeks.Dispose();
        GC.SuppressFinalize(this);
    }
}
