namespace EasyRedmineTool.Desktop.ViewModels;

using Avalonia;
using Avalonia.Styling;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.UI.ViewModels;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

public enum MainPage
{
    Settings,
    TicketList,
    TeamBoard,
    TimeEntries,
    WeeklySummary,
    SeriesBooking,
    About
}

public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly IUpdateCheckService _updateCheckService;
    private readonly ILinkOpener _links;
    private readonly LatestOperation _updateCheck = new();
    private bool _isApplyingThemeFromSettings;
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(IsSettingsVisible), nameof(IsTicketListVisible), nameof(IsTeamBoardVisible), nameof(IsTimeEntriesVisible),
        nameof(IsWeeklySummaryVisible), nameof(IsSeriesBookingVisible), nameof(IsAboutVisible))]
    private MainPage currentPage;

    [ObservableProperty]
    private bool isUpdateAvailable;

    [ObservableProperty]
    private string? latestUpdateVersion;

    [ObservableProperty]
    private string? updateReleaseUrl;

    [ObservableProperty]
    private bool updateOpenFailed;

    public string UpdateBannerMessage =>
        UpdateOpenFailed
            ? UiText.Instance[TextKeys.ShellUpdateOpenFailed]
            : UpdateAvailableMessage;

    public string UpdateAvailableMessage =>
        string.IsNullOrWhiteSpace(LatestUpdateVersion)
            ? UiText.Instance[TextKeys.ShellUpdateAvailable]
            : UiText.Instance.Get(TextKeys.ShellUpdateAvailableVersion, LatestUpdateVersion);

    public string WindowTitle => AppInfo.WindowTitle;

    public MainWindowViewModel(
        SettingsViewModel settingsViewModel,
        TicketListViewModel ticketListViewModel,
        TeamBoardViewModel teamBoardViewModel,
        TimeEntriesViewModel timeEntriesViewModel,
        WeeklySummaryViewModel weeklySummaryViewModel,
        SeriesBookingViewModel seriesBookingViewModel,
        AboutViewModel aboutViewModel,
        IAppSettingsService appSettingsService,
        IUpdateCheckService updateCheckService,
        ILinkOpener links)
    {
        SettingsViewModel = settingsViewModel;
        TicketListViewModel = ticketListViewModel;
        TeamBoardViewModel = teamBoardViewModel;
        TimeEntriesViewModel = timeEntriesViewModel;
        WeeklySummaryViewModel = weeklySummaryViewModel;
        SeriesBookingViewModel = seriesBookingViewModel;
        AboutViewModel = aboutViewModel;
        _appSettingsService = appSettingsService;
        _updateCheckService = updateCheckService;
        _links = links;
        Status = new(appSettingsService, timeEntriesViewModel.TodayEntries);

        SettingsViewModel.SettingsSaved += OnSettingsSaved;
        SettingsViewModel.WorkPreferencesChanged += OnWorkPreferencesChanged;
        WeeklySummaryViewModel.OpenTimeEntryRequested += OnOpenTimeEntryFromSummary;
        TicketListViewModel.BookTicketRequested += OnOpenTimeEntryFromSummary;

        ApplyThemeFromSettings();
        ShowInitialView();
        TimeEntriesViewModel.Timers.ShowTimerReminder();
        CheckForUpdatesOnStartupAsync().Forget();
    }

    public SettingsViewModel SettingsViewModel { get; }
    public TicketListViewModel TicketListViewModel { get; }
    public TeamBoardViewModel TeamBoardViewModel { get; }
    public TimeEntriesViewModel TimeEntriesViewModel { get; }
    public WeeklySummaryViewModel WeeklySummaryViewModel { get; }
    public SeriesBookingViewModel SeriesBookingViewModel { get; }
    public AboutViewModel AboutViewModel { get; }
    public ShellStatusViewModel Status { get; }

    public bool IsSettingsVisible => CurrentPage == MainPage.Settings;
    public bool IsTicketListVisible => CurrentPage == MainPage.TicketList;
    public bool IsTeamBoardVisible => CurrentPage == MainPage.TeamBoard;
    public bool IsTimeEntriesVisible => CurrentPage == MainPage.TimeEntries;
    public bool IsWeeklySummaryVisible => CurrentPage == MainPage.WeeklySummary;
    public bool IsSeriesBookingVisible => CurrentPage == MainPage.SeriesBooking;
    public bool IsAboutVisible => CurrentPage == MainPage.About;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLightMode))]
    private bool _isDarkMode;

    public bool IsLightMode => !IsDarkMode;

    public string ConnectionLabel
    {
        get
        {
            var baseUrl = _appSettingsService.Load().BaseUrl;
            return Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ? uri.Host : UiText.Instance[TextKeys.ShellNotConnected];
        }
    }

    private void OnWorkPreferencesChanged(object? sender, EventArgs e)
    {
        Status.RefreshDailyTarget();
        WeeklySummaryViewModel.RefreshTargets();
    }

    [RelayCommand]
    private void UseLightTheme() => IsDarkMode = false;

    [RelayCommand]
    private void UseDarkTheme() => IsDarkMode = true;

    partial void OnIsDarkModeChanged(bool value)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = value ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        if (!_isApplyingThemeFromSettings)
        {
            _appSettingsService.Update(settings => settings with { IsDarkMode = value });
        }
    }

    partial void OnLatestUpdateVersionChanged(string? value)
    {
        OnPropertyChanged(nameof(UpdateAvailableMessage));
        OnPropertyChanged(nameof(UpdateBannerMessage));
    }

    partial void OnUpdateOpenFailedChanged(bool value) =>
        OnPropertyChanged(nameof(UpdateBannerMessage));

    [RelayCommand]
    private void OpenUpdateRelease()
    {
        if (string.IsNullOrWhiteSpace(UpdateReleaseUrl))
        {
            return;
        }

        UpdateOpenFailed = !_links.TryOpen(UpdateReleaseUrl);
    }

    [RelayCommand]
    private void DismissUpdateNotice()
    {
        IsUpdateAvailable = false;
    }

    [RelayCommand]
    private void OpenSettings()
    {
        ShowSettings();
    }

    [RelayCommand]
    private void OpenTicketList()
    {
        TicketListViewModel.ReloadSettings();
        CurrentPage = MainPage.TicketList;
    }

    [RelayCommand]
    private void OpenTeamBoard()
    {
        TeamBoardViewModel.LoadAsync().Forget();
        CurrentPage = MainPage.TeamBoard;
    }

    [RelayCommand]
    private void OpenTimeEntries()
    {
        TimeEntriesViewModel.ClearFocusedIssue();
        TimeEntriesViewModel.ShowFavoritesOnly = true;
        TimeEntriesViewModel.ReloadFavorites();
        TimeEntriesViewModel.TodayEntries.ReloadAsync().Forget();
        CurrentPage = MainPage.TimeEntries;
    }

    [RelayCommand]
    private void OpenTimer(int issueId)
    {
        TimeEntriesViewModel.SelectTimerTicket(issueId);
        TimeEntriesViewModel.TodayEntries.ReloadAsync().Forget();
        CurrentPage = MainPage.TimeEntries;
    }

    [RelayCommand]
    private void OpenWeeklySummary()
    {
        WeeklySummaryViewModel.PrepareView();
        CurrentPage = MainPage.WeeklySummary;
    }

    [RelayCommand]
    private void OpenSeriesBooking()
    {
        SeriesBookingViewModel.PrepareView();
        CurrentPage = MainPage.SeriesBooking;
    }

    [RelayCommand]
    private void OpenAbout()
    {
        CurrentPage = MainPage.About;
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
        using var operation = _updateCheck.Start();
        try
        {
            var result = await _updateCheckService.CheckForUpdateAsync(operation.Token);
            if (!operation.IsCurrent || !result.IsUpdateAvailable)
            {
                return;
            }

            IsUpdateAvailable = true;
            LatestUpdateVersion = result.LatestVersion;
            UpdateReleaseUrl = result.ReleaseUrl;
            UpdateOpenFailed = false;
            OnPropertyChanged(nameof(UpdateAvailableMessage));
            OnPropertyChanged(nameof(UpdateBannerMessage));
        }
        catch (OperationCanceledException) when (!operation.IsCurrent)
        {
            // App shutdown or a newer check superseded this request.
        }
    }

    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        Status.RefreshPersistenceWarning();
        OnPropertyChanged(nameof(ConnectionLabel));
        TimeEntriesViewModel.ClearFocusedIssue();
        TimeEntriesViewModel.ReloadFavorites();
        ShowInitialView();
    }

    private void OnOpenTimeEntryFromSummary(object? sender, int issueId)
    {
        TimeEntriesViewModel.PrepareForIssue(issueId);
        TimeEntriesViewModel.TodayEntries.ReloadAsync().Forget();
        CurrentPage = MainPage.TimeEntries;
    }

    private void ShowInitialView()
    {
        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            ShowSettings();
            return;
        }

        if (HasUsableFavorites(settings))
        {
            TimeEntriesViewModel.ReloadFavorites();
            TimeEntriesViewModel.TodayEntries.ReloadAsync().Forget();
            CurrentPage = MainPage.TimeEntries;
            return;
        }

        CurrentPage = MainPage.TicketList;
        TimeEntriesViewModel.TodayEntries.ReloadAsync().Forget();
    }

    private static bool HasUsableFavorites(AppSettings settings) =>
        settings.FavoriteTicketIds.Count > 0 &&
        settings.CachedTickets.Any(t => settings.FavoriteTicketIds.Contains(t.Id));

    private void ApplyThemeFromSettings()
    {
        var settings = _appSettingsService.Load();

        _isApplyingThemeFromSettings = true;
        IsDarkMode = settings.IsDarkMode;
        _isApplyingThemeFromSettings = false;
    }

    private void ShowSettings()
    {
        SettingsViewModel.PrepareView();
        CurrentPage = MainPage.Settings;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Status.Dispose();
        _updateCheck.Dispose();
        SettingsViewModel.SettingsSaved -= OnSettingsSaved;
        SettingsViewModel.WorkPreferencesChanged -= OnWorkPreferencesChanged;
        WeeklySummaryViewModel.OpenTimeEntryRequested -= OnOpenTimeEntryFromSummary;
        TicketListViewModel.BookTicketRequested -= OnOpenTimeEntryFromSummary;

        SettingsViewModel.Dispose();
        TicketListViewModel.Dispose();
        TeamBoardViewModel.Dispose();
        TimeEntriesViewModel.Dispose();
        WeeklySummaryViewModel.Dispose();
        SeriesBookingViewModel.Dispose();
        GC.SuppressFinalize(this);
    }
}
