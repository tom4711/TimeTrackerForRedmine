namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

/// <summary>The booking page: the list of tickets and which of them is booked on which day.</summary>
public partial class TimeEntriesViewModel : ViewModelBase, IBookingRowHost, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private readonly ILinkOpener _links;
    private readonly TimeProvider _clock;
    private readonly CancellationTokenSource _lifetime = new();
    // Null while the user has not picked another day: the form then stays on today, also after midnight.
    private DateTime? _chosenBookingDate;
    private DateTime _shownDay;
    private bool _applyingBookingDate;
    private readonly Dictionary<int, FavoriteTimeEntryRowViewModel> _rows = [];
    private readonly SemaphoreSlim _formLoadSlots = new(4);

    // Status and warning lines are kept as state and rendered on read, so a language switch re-renders them.
    private LocalizedMessage _status;
    private LocalizedMessage _warning;

    public string StatusMessage => _status.Render();
    public LocalizedMessage Status => _status;

    public void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    public string WarningMessage => _warning.Render();
    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    public void SetWarning(LocalizedMessage message)
    {
        _warning = message;
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    [ObservableProperty]
    private string favoriteFilterText = string.Empty;

    [ObservableProperty]
    private bool showFavoritesOnly = true;

    [ObservableProperty]
    private string listScopeSummary = string.Empty;

    [ObservableProperty]
    private int? focusedIssueId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRow))]
    private FavoriteTimeEntryRowViewModel? selectedRow;

    /// <summary>Form data (activities, custom fields) is loaded by the view once the detail panel shows the row.</summary>
    public bool HasSelectedRow => SelectedRow is not null;

    public ObservableCollection<FavoriteTimeEntryRowViewModel> FavoriteRows { get; } = [];
    public ObservableCollection<FavoriteTimeEntryRowViewModel> FilteredFavoriteRows { get; } = [];

    public WorkTimerCoordinator Timers { get; }

    public BookingWeekViewModel Week { get; }

    public TodayEntriesViewModel TodayEntries { get; }

    public TimeEntriesViewModel(
        IAppSettingsService appSettingsService,
        ITimeEntryService timeEntryService,
        ILinkOpener links,
        TimeProvider? clock = null)
    {
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _links = links;
        _clock = clock ?? TimeProvider.System;
        _shownDay = Today;

        Timers = new(appSettingsService, _clock);
        Timers.Changed += (_, _) =>
        {
            foreach (var row in _rows.Values) row.NotifyTimer();
        };
        Week = new(appSettingsService, timeEntryService, SelectBookingDate);
        TodayEntries = new(appSettingsService, timeEntryService, _clock, this);

        // Both load a whole week, so each can use what the other one got.
        Week.Loaded += (_, week) => TodayEntries.Show(week);
        TodayEntries.Loaded += (_, week) => Week.Show(week);
        appSettingsService.Connection.Changed += OnConnectionChanged;
    }

    private DateTime Today => _clock.Today();

    public string BookingSectionTitle => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingTitleFavorites : TextKeys.BookingTitleTickets];

    public string SearchPlaceholder => UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingSearchFavorites : TextKeys.BookingSearchTickets];

    partial void OnShowFavoritesOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(BookingSectionTitle));
        OnPropertyChanged(nameof(SearchPlaceholder));
    }

    public override void RefreshLocalized()
    {
        base.RefreshLocalized();

        // ListScopeSummary is stored text, so rebuild it from the row counts, filter and scope that produced it.
        UpdateListScopeSummary();
    }

    public async Task HandleEntryCreatedAsync(
        FavoriteTimeEntryRowViewModel row,
        DateTime spentOn)
    {
        if (!row.IsCurrentConnection) return;
        try
        {
            UpdateCachedTicketLastTimeEntry(row.Ticket.Id, spentOn);
            await _appSettingsService.FlushAsync();
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            row.AddWarning(TextKeys.BookingSavedCacheWarning);
        }
        if (!row.IsCurrentConnection) return;
        foreach (var favoriteRow in FavoriteRows.Where(item => item.Ticket.Id == row.Ticket.Id))
        {
            if (favoriteRow.Ticket.LastTimeEntryOn is null || spentOn >= favoriteRow.Ticket.LastTimeEntryOn)
            {
                favoriteRow.UpdateTicket(favoriteRow.Ticket with { LastTimeEntryOn = spentOn });
            }
        }

        var orderedRows = FavoriteRows
            .OrderByDescending(item => item.Ticket.LastTimeEntryOn.HasValue)
            .ThenByDescending(item => item.Ticket.LastTimeEntryOn)
            .ThenBy(item => item.Ticket.Id)
            .ToList();
        for (var index = 0; index < orderedRows.Count; index++)
        {
            FavoriteRows.Move(FavoriteRows.IndexOf(orderedRows[index]), index);
        }

        ApplyFavoriteFilter();
        var commitMessage = Status;
        if (!await ReloadWeekAndTodayAsync() && row.IsCurrentConnection)
        {
            SetStatus(commitMessage);
            row.AddWarning(TextKeys.BookingSavedOverviewWarning);
        }
    }

    /// <summary>The shown week already contains today in most cases; only then is one request enough.</summary>
    private async Task<bool> ReloadWeekAndTodayAsync()
    {
        var weekLoaded = await ShowBookingWeekAsync(reload: true);
        return weekLoaded && Week.Monday == WorkCalendar.MondayOf(Today)
            || await TodayEntries.RefreshAsync();
    }

    /// <summary>Shows what the server really has, and keeps the message that asks the user to check it.</summary>
    public async Task RefreshAfterUnknownOutcomeAsync()
    {
        var message = Status;
        var connection = _appSettingsService.Connection.Token;
        await ReloadWeekAndTodayAsync();
        if (!connection.IsCancellationRequested) SetStatus(message);
    }

    [RelayCommand]
    public void ReloadFavorites()
    {
        var settings = _appSettingsService.Load();
        var favorites = settings.FavoriteTicketIds.ToHashSet();
        var listed = (ShowFavoritesOnly
                ? settings.CachedTickets.Where(t => favorites.Contains(t.Id))
                : settings.CachedTickets)
            .ToList();
        var listedIds = listed.Select(t => t.Id).ToHashSet();
        var timed = settings.WorkTimers.Where(timer => !listedIds.Contains(timer.IssueId))
            .Select(timer => settings.CachedTickets.FirstOrDefault(t => t.Id == timer.IssueId) ?? TicketOf(timer));
        var tickets = listed.Concat(timed)
            .OrderByDescending(t => t.LastTimeEntryOn.HasValue)
            .ThenByDescending(t => t.LastTimeEntryOn)
            .ThenBy(t => t.Id).ToList();
        FavoriteRows.Clear();
        foreach (var ticket in tickets)
        {
            if (!_rows.TryGetValue(ticket.Id, out var row))
            {
                row = new FavoriteTimeEntryRowViewModel(this, ticket, _appSettingsService, _timeEntryService, _links, Timers, _clock);
                _rows.Add(ticket.Id, row);
            }
            else row.UpdateTicket(ticket);
            FavoriteRows.Add(row);
        }

        ApplyFavoriteFilter();
        Timers.Refresh();
        FollowCalendar();

        if (FavoriteRows.Count == 0)
        {
            SetStatus(LocalizedMessage.FromKey(ShowFavoritesOnly ? TextKeys.BookingEmptyFavorites : TextKeys.BookingEmptyTickets));
        }
        else if (string.IsNullOrWhiteSpace(FavoriteFilterText) && FocusedIssueId is null)
        {
            SetStatus(LocalizedMessage.None);
        }
    }

    [RelayCommand]
    private void ShowFavoritesOnlyView()
    {
        if (ShowFavoritesOnly)
        {
            return;
        }

        ShowFavoritesOnly = true;
        ReloadFavorites();
    }

    [RelayCommand]
    private void ShowAllTicketsView()
    {
        if (!ShowFavoritesOnly)
        {
            return;
        }

        ShowFavoritesOnly = false;
        ReloadFavorites();
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        _rows.Clear();
        _chosenBookingDate = null;
        SelectedRow = null;
        FavoriteRows.Clear();
        FilteredFavoriteRows.Clear();
        TodayEntries.Clear();
        Week.Clear();
        SetWarning(LocalizedMessage.None);
        FocusedIssueId = null;
        Timers.Refresh();
    }

    public bool IsClosed => _lifetime.IsCancellationRequested;

    public async Task LoadRowFormAsync(FavoriteTimeEntryRowViewModel row, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _lifetime.Token, _appSettingsService.Connection.Token);
        await _formLoadSlots.WaitAsync(linked.Token);
        try
        {
            linked.Token.ThrowIfCancellationRequested();
            if (row.IsCurrentConnection) await row.LoadActivitiesAsync(linked.Token);
            linked.Token.ThrowIfCancellationRequested();
        }
        finally { _formLoadSlots.Release(); }
    }

    partial void OnFavoriteFilterTextChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            FocusedIssueId = null;
        }

        ApplyFavoriteFilter();
    }

    public void PrepareForIssue(int issueId)
    {
        var settings = _appSettingsService.Load();
        var ticket = settings.CachedTickets.FirstOrDefault(t => t.Id == issueId)
            ?? (settings.WorkTimers.FirstOrDefault(timer => timer.IssueId == issueId) is { } timer ? TicketOf(timer) : null);

        if (ticket is null)
        {
            ReloadFavorites();
            FocusedIssueId = null;
            FavoriteFilterText = string.Empty;
            ApplyFavoriteFilter();
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingNotInLocalList, issueId));
            return;
        }

        if (!settings.FavoriteTicketIds.Contains(issueId))
        {
            ShowFavoritesOnly = false;
        }

        ReloadFavorites();
        FocusedIssueId = issueId;
        FavoriteFilterText = string.Empty;
        ApplyFavoriteFilter();
        SetStatus(LocalizedMessage.None);
    }

    public void ClearFocusedIssue()
    {
        if (FocusedIssueId is null)
        {
            return;
        }

        FocusedIssueId = null;
        UpdateRowFocusStates();
    }

    private void ApplyFavoriteFilter()
    {
        var previousSelection = SelectedRow;
        FilteredFavoriteRows.Clear();
        foreach (var row in FavoriteRows.Where(row => MatchesFavoriteFilter(row.Ticket)))
        {
            FilteredFavoriteRows.Add(row);
        }

        var focused = FocusedIssueId is int focusedId
            ? FilteredFavoriteRows.FirstOrDefault(row => row.Ticket.Id == focusedId)
            : null;
        SelectedRow = focused
            ?? (previousSelection is not null && FilteredFavoriteRows.Contains(previousSelection) ? previousSelection : FilteredFavoriteRows.FirstOrDefault());

        UpdateRowFocusStates();
        UpdateListScopeSummary();
    }

    partial void OnSelectedRowChanged(FavoriteTimeEntryRowViewModel? value)
    {
        if (value is not null)
        {
            ApplyBookingDate(value);
        }

        ShowBookingWeekAsync().Forget();
    }

    private void ApplyBookingDate(FavoriteTimeEntryRowViewModel row)
    {
        var bookingDate = _chosenBookingDate ?? Today;
        if (row.SpentOn?.Date == bookingDate)
        {
            return;
        }

        _applyingBookingDate = true;
        try
        {
            row.SpentOn = bookingDate;
        }
        finally
        {
            _applyingBookingDate = false;
        }
    }

    /// <summary>Moves everything that means "today" along when the app stayed open past midnight.</summary>
    private void FollowCalendar()
    {
        var today = Today;
        if (_shownDay == today)
        {
            return;
        }

        _shownDay = today;
        if (_chosenBookingDate is null && SelectedRow is { SpentOn: not null } selected)
        {
            ApplyBookingDate(selected);
            ShowBookingWeekAsync().Forget();
        }

        foreach (var row in _rows.Values)
        {
            row.NotifyRelativeDates();
        }

        TodayEntries.StartNewDay();
    }

    private void UpdateListScopeSummary() =>
        ListScopeSummary = TicketListScope.Describe(
            FavoriteRows.Count, FilteredFavoriteRows.Count, narrowed: !string.IsNullOrWhiteSpace(FavoriteFilterText), ShowFavoritesOnly).Render();

    private void UpdateRowFocusStates()
    {
        foreach (var row in FavoriteRows)
        {
            row.IsFocused = FocusedIssueId == row.Ticket.Id;
        }
    }

    private bool MatchesFavoriteFilter(IssueDto ticket) =>
        (FocusedIssueId is not { } focused || ticket.Id == focused) && TicketSearch.Matches(ticket, FavoriteFilterText);

    private void UpdateCachedTicketLastTimeEntry(int issueId, DateTime spentOn) =>
        _appSettingsService.Update(settings => settings with
        {
            CachedTickets =
            [
                .. settings.CachedTickets.Select(ticket =>
                    ticket.Id == issueId && (ticket.LastTimeEntryOn is null || spentOn >= ticket.LastTimeEntryOn)
                        ? ticket with { LastTimeEntryOn = spentOn }
                        : ticket)
            ]
        });

    public void Dispose()
    {
        _appSettingsService.Connection.Changed -= OnConnectionChanged;
        TodayEntries.Dispose();
        Week.Dispose();
        _lifetime.Cancel();
        GC.SuppressFinalize(this);
    }

    public void BookingDateChanged(FavoriteTimeEntryRowViewModel row)
    {
        if (_applyingBookingDate || row != SelectedRow)
        {
            return;
        }

        if (row.SpentOn is { } date)
        {
            _chosenBookingDate = date.Date == Today ? null : date.Date;
        }

        ShowBookingWeekAsync().Forget();
    }

    private Task<bool> ShowBookingWeekAsync(bool reload = false) => Week.ShowAsync(SelectedRow?.SpentOn?.Date, reload);

    private void SelectBookingDate(DateTime date)
    {
        if (SelectedRow is not null)
        {
            SelectedRow.SpentOn = date;
        }
    }

    /// <summary>Called once a second by the view: updates the elapsed times and notices a new day.</summary>
    public void Tick()
    {
        FollowCalendar();
        Timers.Tick();
        foreach (var timer in Timers.ActiveTimers.Where(timer => timer.IsRunning))
        {
            if (_rows.TryGetValue(timer.IssueId, out var row)) row.NotifyElapsed();
        }
    }

    /// <summary>Back from the background (phone).</summary>
    public void OnAppResumed()
    {
        Tick();
        Timers.OnAppResumed();
    }

    /// <summary>Shows the booking form of a ticket with a timer, whether or not it is a favorite.</summary>
    public void SelectTimerTicket(int issueId)
    {
        ClearFocusedIssue();
        FavoriteFilterText = string.Empty;
        ReloadFavorites();
        if (FilteredFavoriteRows.FirstOrDefault(row => row.Ticket.Id == issueId) is { } selected) SelectedRow = selected;
    }

    /// <summary>A ticket with a timer stays bookable even when the ticket list no longer contains it.</summary>
    private static IssueDto TicketOf(WorkTimerState timer) => new()
    {
        Id = timer.IssueId,
        Subject = timer.Subject,
        Project = timer.ProjectId is { } projectId ? new() { Id = projectId, Name = timer.ProjectName ?? string.Empty } : null
    };
}
