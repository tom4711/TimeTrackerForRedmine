namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.SeriesBooking;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.Generic;
using System.Collections.ObjectModel;

public partial class SeriesBookingViewModel : BookingFormViewModel, IDisposable
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly SeriesBookingService _seriesBooking;
    private readonly TimeProvider _clock;
    private readonly LatestOperation _ticketDetailsLoad;
    private readonly LatestOperation _ticketFilter;
    private CancellationTokenSource? _stopBooking;
    private SeriesBookingRequest? _confirmed;
    private LocalizedMessage _status;
    private readonly List<LocalizedMessage> _warnings = [];
    private LocalizedMessage _ticketListScope;

    [ObservableProperty]
    private IssueDto? selectedTicket;

    [ObservableProperty]
    private string ticketFilterText = string.Empty;

    [ObservableProperty]
    private bool showFavoritesOnly = true;

    [ObservableProperty]
    private DateTimeOffset? fromDate;

    [ObservableProperty]
    private DateTimeOffset? toDate;

    [ObservableProperty]
    private bool includeMonday = true;

    [ObservableProperty]
    private bool includeTuesday = true;

    [ObservableProperty]
    private bool includeWednesday = true;

    [ObservableProperty]
    private bool includeThursday = true;

    [ObservableProperty]
    private bool includeFriday = true;

    [ObservableProperty]
    private bool includeSaturday;

    [ObservableProperty]
    private bool includeSunday;

    [ObservableProperty]
    private string hours = "2";

    [ObservableProperty]
    private string comments = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBook))]
    [NotifyCanExecuteChangedFor(nameof(CancelBookingCommand))]
    private bool isBooking;

    /// <summary>True when activities or additional fields could not be loaded, as opposed to the server having none.</summary>
    [ObservableProperty]
    private bool hasFormLoadError;

    [ObservableProperty]
    private bool showBookingConfirmation;

    /// <summary>Status line, kept as state so it is rendered in the active language each time it is read.</summary>
    public string StatusMessage
    {
        get => _status.Render();
        set => SetStatus(LocalizedMessage.Literal(value));
    }

    public string WarningMessage
    {
        get => string.Join(" ", _warnings.Select(warning => warning.Render()));
        set
        {
            _warnings.Clear();
            if (!string.IsNullOrEmpty(value))
            {
                _warnings.Add(LocalizedMessage.Literal(value));
            }

            NotifyWarningChanged();
        }
    }

    public string BookingConfirmationText => _confirmed is null ? string.Empty : Describe(_confirmed);

    public string TicketListScopeSummary => _ticketListScope.Render();

    /// <summary>Example text for the hours box, e.g. "z. B. 2" or "e.g. 2". The typed value is never rewritten.</summary>
    public string HoursExamplePlaceholder => UiText.Instance.Get(TextKeys.BookingHoursExample, UiFormats.HoursInput(2));

    public SeriesBookingViewModel(
        IAppSettingsService appSettingsService,
        ITimeEntryService timeEntryService,
        SeriesBookingService seriesBooking,
        TimeProvider? clock = null)
        : base(appSettingsService, timeEntryService)
    {
        _appSettingsService = appSettingsService;
        _seriesBooking = seriesBooking;
        _clock = clock ?? TimeProvider.System;
        toDate = _clock.Today();
        fromDate = _clock.Today().AddDays(-20);
        _ticketDetailsLoad = new(appSettingsService.Connection);
        _ticketFilter = new(appSettingsService.Connection);
        Preview = new(timeEntryService, appSettingsService.Connection);
        Preview.Changed += (_, _) =>
        {
            InvalidateBookingConfirmation();
            OnPropertyChanged(nameof(CanBook));
        };
        Preview.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preview.IsLoading)) OnPropertyChanged(nameof(CanBook));
        };
        appSettingsService.Connection.Changed += OnConnectionChanged;
    }

    public ObservableCollection<IssueDto> Tickets { get; } = [];

    public SeriesPreviewViewModel Preview { get; }

    public string DatePickerDayFormat => UiLanguages.Current.DatePickerDayFormat;

    public string DatePickerMonthFormat => UiLanguages.Current.DatePickerMonthFormat;

    public string DatePickerYearFormat => UiLanguages.Current.DatePickerYearFormat;

    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    public string TicketSearchPlaceholder =>
        UiText.Instance[ShowFavoritesOnly ? TextKeys.BookingSearchFavorites : TextKeys.BookingSearchTickets];

    public bool CanBook => Preview.IsReady && Preview.SelectedRows.Count > 0 && !Preview.IsLoading && !IsBooking;

    public string BookingConfirmationActionLabel => _confirmed is { Dates.Count: 1 }
        ? UiText.Instance[TextKeys.SeriesConfirmOne]
        : UiText.Instance.Get(TextKeys.SeriesConfirmMany, _confirmed?.Dates.Count ?? 0);

    public void PrepareView()
    {
        ReloadTickets();
        SetStatus(LocalizedMessage.None);

        if (SelectedTicket is not null)
        {
            LoadTicketDetailsAsync().Forget();
        }
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        _ticketDetailsLoad.Cancel();
        _ticketFilter.Cancel();
        Preview.Clear();
        Tickets.Clear();
        SelectedTicket = null;
        ClearForm();
        SetConfirmed(null);
        Comments = string.Empty;
        TicketFilterText = string.Empty;
        _ticketFilter.Cancel();
        SetTicketListScope(LocalizedMessage.None);
        SetStatus(LocalizedMessage.None);
        ClearWarnings();
    }

    partial void OnSelectedTicketChanged(IssueDto? value)
    {
        Preview.Clear();
        LoadTicketDetailsAsync().Forget();
    }

    partial void OnFromDateChanged(DateTimeOffset? value) => Preview.Clear();
    partial void OnToDateChanged(DateTimeOffset? value) => Preview.Clear();
    partial void OnHoursChanged(string value) => Preview.Clear();
    protected override void OnActivitySelected() => InvalidateBookingConfirmation();
    partial void OnCommentsChanged(string value) => InvalidateBookingConfirmation();

    partial void OnShowFavoritesOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(TicketSearchPlaceholder));
        ReloadTickets();
    }

    partial void OnTicketFilterTextChanged(string value)
    {
        ReloadTicketsDebouncedAsync().Forget();
    }

    private async Task ReloadTicketsDebouncedAsync()
    {
        using var operation = _ticketFilter.Start();
        try
        {
            await Task.Delay(250, operation.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (operation.IsCurrent)
        {
            ReloadTickets();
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
    }

    [RelayCommand]
    private void ShowAllTicketsView()
    {
        if (!ShowFavoritesOnly)
        {
            return;
        }

        ShowFavoritesOnly = false;
    }

    partial void OnIncludeMondayChanged(bool value) => Preview.Clear();
    partial void OnIncludeTuesdayChanged(bool value) => Preview.Clear();
    partial void OnIncludeWednesdayChanged(bool value) => Preview.Clear();
    partial void OnIncludeThursdayChanged(bool value) => Preview.Clear();
    partial void OnIncludeFridayChanged(bool value) => Preview.Clear();
    partial void OnIncludeSaturdayChanged(bool value) => Preview.Clear();
    partial void OnIncludeSundayChanged(bool value) => Preview.Clear();

    [RelayCommand]
    private void ApplyLastWeekPreset() => ApplyPreset(days: 7);

    [RelayCommand]
    private void ApplyLast2WeeksPreset() => ApplyPreset(days: 14);

    [RelayCommand]
    private void ApplyLast3WeeksPreset() => ApplyPreset(days: 21);

    [RelayCommand]
    private void SelectWeekdaysOnly()
    {
        IncludeMonday = true;
        IncludeTuesday = true;
        IncludeWednesday = true;
        IncludeThursday = true;
        IncludeFriday = true;
        IncludeSaturday = false;
        IncludeSunday = false;
    }

    [RelayCommand]
    private void SelectAllWeekdays()
    {
        IncludeMonday = true;
        IncludeTuesday = true;
        IncludeWednesday = true;
        IncludeThursday = true;
        IncludeFriday = true;
        IncludeSaturday = true;
        IncludeSunday = true;
    }

    private void ApplyPreset(int days)
    {
        ToDate = _clock.Today();
        FromDate = _clock.Today().AddDays(-days);
        SelectWeekdaysOnly();
        SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusPreset, days));
    }

    [RelayCommand]
    private async Task RefreshPreviewAsync() => await LoadPreviewAsync();

    /// <summary>False when the input is incomplete, the days could not be checked or the load is no longer wanted.</summary>
    private async Task<bool> LoadPreviewAsync(
        IReadOnlyCollection<DateTime>? booked = null,
        IReadOnlySet<DateTime>? selected = null)
    {
        if (Preview.IsLoading || IsBooking)
        {
            return false;
        }

        if (SelectedTicket is null)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoTicket));
            return false;
        }

        if (!FromDate.HasValue || !ToDate.HasValue)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoDates));
            return false;
        }

        if (ToDate.Value.Date < FromDate.Value.Date)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusEndBeforeStart));
            return false;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingValidationHours));
            return false;
        }

        if (SelectedActivity is null)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingValidationActivity));
            return false;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return false;
        }

        var selectedWeekdays = GetSelectedWeekdays();
        if (selectedWeekdays.Count == 0)
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoWeekday));
            return false;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetStatus(customFieldError.Value);
            return false;
        }

        var plannedDates = SeriesBookingPlanner.GenerateDates(FromDate.Value.Date, ToDate.Value.Date, selectedWeekdays);
        if (plannedDates.Count == 0)
        {
            Preview.Clear();
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusNoMatchingDays));
            return false;
        }

        SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusChecking));
        var plan = new SeriesPlan(
            settings.GetConnection(), SelectedTicket.Id, plannedDates, FromDate.Value.Date, ToDate.Value.Date, parsedHours);
        if (await Preview.LoadAsync(plan, booked, selected) is not { } result)
        {
            return false;
        }

        SetStatus(result.Message);
        return result.Success;
    }

    [RelayCommand]
    private void RequestBookSeries()
    {
        if (!CanBook || SelectedTicket is null || SelectedActivity is null)
        {
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetStatus(customFieldError.Value);
            return;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingValidationHours));
            return;
        }

        var selectedRows = Preview.SelectedRows;
        SetConfirmed(new SeriesBookingRequest(
            SelectedTicket,
            SelectedActivity.Id,
            parsedHours,
            Comments,
            TimeEntryCustomFieldSupport.Capture(CustomFields),
            [.. selectedRows.Select(row => row.Date)],
            selectedRows.Count(row => row.HasConflict)));
        ShowBookingConfirmation = true;
    }

    [RelayCommand]
    private void CancelBookSeriesConfirmation() => ShowBookingConfirmation = false;

    /// <summary>The day that is being sent still finishes; the following days stay selected.</summary>
    [RelayCommand(CanExecute = nameof(CanCancelBooking))]
    private void CancelBooking()
    {
        _stopBooking?.Cancel();
        CancelBookingCommand.NotifyCanExecuteChanged();
        SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusCancelling));
    }

    private bool CanCancelBooking => _stopBooking is { IsCancellationRequested: false };

    [RelayCommand]
    private async Task ConfirmBookSeriesAsync()
    {
        if (!ShowBookingConfirmation || IsBooking || _confirmed is not { } request)
        {
            return;
        }

        ShowBookingConfirmation = false;
        var rows = Preview.SelectedRows.Where(row => request.Dates.Contains(row.Date)).ToDictionary(row => row.Date);
        if (rows.Count != request.Dates.Count)
        {
            SetStatus(LocalizedMessage.FromKey(
                rows.Count == 0 ? TextKeys.SeriesStatusNoDaysToBook : TextKeys.SeriesStatusPreviewChanged));
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetStatus(customFieldError.Value);
            return;
        }

        var connection = _appSettingsService.Connection.Token;
        var version = Preview.Version;
        ClearWarnings();

        var result = await SendAsync(settings.GetConnection(), request, rows, connection);
        if (IsOutdated())
        {
            return;
        }

        var summary = Summarize(result);
        SetStatus(summary);
        if ((result.Unknown is not null || result.WasStopped) && result.Failures.Count > 0)
        {
            AddWarning(DescribeFailure(result.Failures[0]));
        }

        if (result.Booked.Count > 0)
        {
            var warning = await SaveDefaultsAsync(request);
            if (IsOutdated())
            {
                return;
            }

            if (warning is not null) AddWarning(warning.Value);
        }

        if (result.Booked.Count > 0 || result.Unknown is not null)
        {
            var refresh = RefreshAfterBookingAsync(result.Booked);
            version = Preview.Version;
            var warning = await refresh;
            if (IsOutdated())
            {
                return;
            }

            if (warning is not null) AddWarning(warning.Value);
        }

        if (result.Booked.Count == request.Dates.Count)
        {
            Comments = string.Empty;
        }

        SetStatus(summary);

        // The user moved on: the result no longer belongs to what the form shows.
        bool IsOutdated() => connection.IsCancellationRequested || version != Preview.Version;
    }

    private async Task<SeriesBookingResult> SendAsync(
        RedmineConnection connection,
        SeriesBookingRequest request,
        Dictionary<DateTime, SeriesBookingPreviewRowViewModel> rows,
        CancellationToken connectionToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(connectionToken);
        _stopBooking = stop;
        IsBooking = true;
        try
        {
            return await _seriesBooking.BookAsync(connection, request, ShowProgress, stop.Token);
        }
        finally
        {
            _stopBooking = null;
            IsBooking = false;
        }

        void ShowProgress(SeriesBookingProgress step)
        {
            if (connectionToken.IsCancellationRequested)
            {
                return;
            }

            switch (step.Result)
            {
                case null:
                    SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusBooking, step.Number, step.Count, step.Date));
                    break;
                case { Success: true }:
                    rows[step.Date].MarkBooked();
                    break;
                case { Outcome: TimeEntryOutcome.Unknown }:
                    rows[step.Date].IsSelected = false;
                    AddWarning(step.Result.Localized);
                    break;
            }
        }
    }

    private static LocalizedMessage Summarize(SeriesBookingResult result)
    {
        var booked = result.Booked.Count;
        if (result.Unknown is { } unknown)
        {
            return LocalizedMessage.FromKey(TextKeys.SeriesStatusOutcomeUnknown, booked, result.Planned, unknown.Date);
        }

        if (result.WasStopped)
        {
            return LocalizedMessage.FromKey(TextKeys.SeriesStatusCancelled, booked, result.Planned);
        }

        if (result.Failures.Count > 0)
        {
            return LocalizedMessage.FromKey(
                TextKeys.SeriesStatusCreatedPartial, booked, result.Failures.Count, DescribeFailure(result.Failures[0]));
        }

        return booked == 1
            ? LocalizedMessage.FromKey(TextKeys.SeriesStatusCreatedOne)
            : LocalizedMessage.FromKey(TextKeys.SeriesStatusCreated, booked);
    }

    private static LocalizedMessage DescribeFailure(SeriesDayProblem failure) =>
        LocalizedMessage.FromKey(TextKeys.SeriesStatusRowFailed, failure.Date, failure.Reason);

    private async Task<LocalizedMessage?> SaveDefaultsAsync(SeriesBookingRequest request)
    {
        try
        {
            TimeEntryCustomFields.SaveDefaults(_appSettingsService, request.CustomFields);
            await _appSettingsService.FlushAsync();
            return null;
        }
        catch (Exception ex)
        {
            return LocalizedMessage.FromKey(TextKeys.SeriesWarningDefaultsNotSaved, ex.Message);
        }
    }

    /// <summary>The days that are still open stay selected.</summary>
    private async Task<LocalizedMessage?> RefreshAfterBookingAsync(IReadOnlyCollection<DateTime> booked)
    {
        try
        {
            var open = Preview.SelectedRows.Select(row => row.Date).ToHashSet();
            return await LoadPreviewAsync(booked, open)
                ? null
                : LocalizedMessage.FromKey(TextKeys.SeriesWarningPreviewNotRefreshed, _status);
        }
        catch (Exception ex)
        {
            return LocalizedMessage.FromKey(TextKeys.SeriesWarningPreviewNotRefreshed, ex.Message);
        }
    }

    private void SetStatus(LocalizedMessage message)
    {
        _status = message;
        OnPropertyChanged(nameof(StatusMessage));
    }

    private void AddWarning(LocalizedMessage message)
    {
        _warnings.Add(message);
        NotifyWarningChanged();
    }

    private void ClearWarnings()
    {
        _warnings.Clear();
        NotifyWarningChanged();
    }

    private void NotifyWarningChanged()
    {
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    private void SetConfirmed(SeriesBookingRequest? request)
    {
        _confirmed = request;
        OnPropertyChanged(nameof(BookingConfirmationText));
        OnPropertyChanged(nameof(BookingConfirmationActionLabel));
    }

    private void SetTicketListScope(LocalizedMessage scope)
    {
        _ticketListScope = scope;
        OnPropertyChanged(nameof(TicketListScopeSummary));
    }

    private static string Describe(SeriesBookingRequest request)
    {
        var count = request.Dates.Count;
        var hours = UiFormats.Hours(request.Hours);
        var total = UiFormats.Hours(count * request.Hours);
        return string.Join(
            "\n",
            count == 1
                ? UiText.Instance.Get(TextKeys.SeriesConfirmEntriesOne, hours, total)
                : UiText.Instance.Get(TextKeys.SeriesConfirmEntries, count, hours, total),
            UiText.Instance.Get(TextKeys.SeriesConfirmPeriod, UiFormats.Date(request.Dates[0]), UiFormats.Date(request.Dates[^1])),
            UiText.Instance.Get(TextKeys.SeriesConfirmTicket, request.Ticket.Id, request.Ticket.Subject ?? string.Empty),
            request.ConflictCount == 0
                ? UiText.Instance[TextKeys.SeriesConfirmNoConflicts]
                : UiText.Instance.Get(TextKeys.SeriesConfirmConflicts, request.ConflictCount));
    }

    private void ReloadTickets()
    {
        var settings = _appSettingsService.Load();
        var favoriteIds = settings.FavoriteTicketIds.ToHashSet();

        var scopedTickets = (ShowFavoritesOnly
                ? settings.CachedTickets.Where(ticket => favoriteIds.Contains(ticket.Id))
                : settings.CachedTickets)
            .ToList();

        var orderedTickets = scopedTickets
            .OrderByDescending(ticket => favoriteIds.Contains(ticket.Id))
            .ThenBy(ticket => ticket.Id)
            .ToList();

        var filteredTickets = orderedTickets
            .Where(ticket => TicketSearch.Matches(ticket, TicketFilterText))
            .ToList();

        Tickets.Clear();
        foreach (var ticket in filteredTickets)
        {
            Tickets.Add(ticket);
        }

        if (SelectedTicket is null || Tickets.All(ticket => ticket.Id != SelectedTicket.Id))
        {
            SelectedTicket = Tickets.FirstOrDefault(ticket => favoriteIds.Contains(ticket.Id))
                ?? Tickets.FirstOrDefault();
        }

        SetTicketListScope(TicketListScope.Describe(
            orderedTickets.Count, Tickets.Count, narrowed: !string.IsNullOrWhiteSpace(TicketFilterText), ShowFavoritesOnly));
    }

    [RelayCommand]
    private Task ReloadTicketDetailsAsync() => LoadTicketDetailsAsync();

    private async Task LoadTicketDetailsAsync()
    {
        var ticket = SelectedTicket;
        _ticketDetailsLoad.Cancel();

        ClearForm();
        Preview.Clear();
        if (HasFormLoadError)
        {
            HasFormLoadError = false;
            SetStatus(LocalizedMessage.None);
        }

        if (ticket is null)
        {
            return;
        }

        using var operation = _ticketDetailsLoad.Start();
        try
        {
            if (await LoadFormAsync(ticket.Id, ticket.Project?.Id, operation.Token)) InvalidateBookingConfirmation();
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            // Another ticket or connection was chosen.
        }
        catch (Exception ex)
        {
            HasFormLoadError = true;
            SetStatus(LocalizedMessage.FromKey(TextKeys.SeriesStatusFormLoadFailed, ex));
        }
    }

    public void Dispose()
    {
        _appSettingsService.Connection.Changed -= OnConnectionChanged;
        _ticketDetailsLoad.Dispose();
        _ticketFilter.Dispose();
        Preview.Dispose();
        GC.SuppressFinalize(this);
    }

    private IReadOnlySet<DayOfWeek> GetSelectedWeekdays() =>
        SeriesBookingWeekdays.FromFlags(
            IncludeMonday,
            IncludeTuesday,
            IncludeWednesday,
            IncludeThursday,
            IncludeFriday,
            IncludeSaturday,
            IncludeSunday);

    private void InvalidateBookingConfirmation()
    {
        if (ShowBookingConfirmation)
        {
            ShowBookingConfirmation = false;
        }
    }
}
