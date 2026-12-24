namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Globalization;

public partial class FavoriteTimeEntryRowViewModel : BookingFormViewModel
{
    private readonly IBookingRowHost _page;
    private readonly WorkTimerCoordinator _timers;
    private readonly TimeProvider _clock;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private readonly ILinkOpener _links;
    private readonly CancellationToken _connection;
    private Task? _formLoadTask;
    private bool _formReady;

    // Warnings are kept as catalog keys and rendered on read, so they follow the language and can be removed by key.
    private readonly List<string> _warningKeys = [];

    public string WarningMessage =>
        string.Join(" ", _warningKeys.Select(key => UiText.Instance[key]));

    public bool HasWarningMessage => _warningKeys.Count > 0;

    // Status lines are state too: a catalog key with raw arguments, or literal service text.
    private LocalizedMessage _rowStatus;
    private LocalizedMessage _validation;

    public string RowStatusMessage => _rowStatus.Render();

    public string ValidationMessage => _validation.Render();

    private void SetRowStatus(LocalizedMessage message)
    {
        _rowStatus = message;
        OnPropertyChanged(nameof(RowStatusMessage));
        OnPropertyChanged(nameof(HasRowStatusMessage));
    }

    private void SetValidation(LocalizedMessage message)
    {
        _validation = message;
        OnPropertyChanged(nameof(ValidationMessage));
        OnPropertyChanged(nameof(HasValidationMessage));
    }

    public bool IsCurrentConnection => !_connection.IsCancellationRequested;

    /// <summary>Adds the warning for a catalog key; adding a key that is already shown has no effect.</summary>
    internal void AddWarning(string key)
    {
        if (_warningKeys.Contains(key, StringComparer.Ordinal)) return;
        _warningKeys.Add(key);
        NotifyWarningsChanged();
    }

    private void RemoveWarning(string key)
    {
        if (_warningKeys.RemoveAll(existing => string.Equals(existing, key, StringComparison.Ordinal)) > 0)
        {
            NotifyWarningsChanged();
        }
    }

    private void ClearWarnings()
    {
        if (_warningKeys.Count == 0) return;
        _warningKeys.Clear();
        NotifyWarningsChanged();
    }

    private void NotifyWarningsChanged()
    {
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    [ObservableProperty]
    private string hours = AppConstants.DefaultHours;

    [ObservableProperty]
    private DateTime? spentOn;

    [ObservableProperty]
    private DateTime calendarDisplayDate;

    [ObservableProperty]
    private string comments = string.Empty;

    [ObservableProperty]
    private bool areDetailsExpanded;

    [ObservableProperty]
    private bool isSubmitting;

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

    public bool HasRowStatusMessage => !string.IsNullOrWhiteSpace(RowStatusMessage);

    public bool HasEntryDetails =>
        !string.IsNullOrWhiteSpace(Comments) || CustomFields.Any(customField => !string.IsNullOrWhiteSpace(customField.Value));

    public string EntryDetailsHeader =>
        UiText.Instance[HasEntryDetails ? TextKeys.BookingDetailsFilled : TextKeys.BookingDetailsOptional];

    [ObservableProperty]
    private bool isFocused;

    public FavoriteTimeEntryRowViewModel(
        IBookingRowHost page,
        IssueDto ticket,
        IAppSettingsService appSettingsService,
        ITimeEntryService timeEntryService,
        ILinkOpener links,
        WorkTimerCoordinator timers,
        TimeProvider clock) : base(appSettingsService, timeEntryService)
    {
        _page = page;
        _timers = timers;
        _clock = clock;
        Ticket = ticket;
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _links = links;
        SpentOn = clock.Today();
        _connection = appSettingsService.Connection.Token;
    }

    public IssueDto Ticket { get; private set; }

    internal void UpdateTicket(IssueDto ticket)
    {
        Ticket = ticket;
        OnPropertyChanged(nameof(Ticket));
    }

    public async Task EnsureFormLoadedAsync(CancellationToken cancellationToken = default)
    {
        while (!_formReady && IsCurrentConnection && !_page.IsClosed && !cancellationToken.IsCancellationRequested)
        {
            var task = _formLoadTask ??= _page.LoadRowFormAsync(this, cancellationToken);
            try
            {
                await task.WaitAsync(cancellationToken);
                if (IsCurrentConnection && !cancellationToken.IsCancellationRequested)
                {
                    _formReady = true;
                    RemoveWarning(TextKeys.BookingFormLoadFailed);
                }
                return;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && task.IsCompleted)
            {
                // A newly visible container may have joined the previous container's canceled load.
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                ErrorLog.Report(ex);
                AddWarning(TextKeys.BookingFormLoadFailed);
                return;
            }
            finally { if (task.IsCompleted && _formLoadTask == task) _formLoadTask = null; }
        }
    }

    public string SelectedDateLabel =>
        SpentOn is { } date ? UiFormats.DateWithWeekday(date) : UiText.Instance[TextKeys.BookingNoDate];

    /// <summary>Date pattern of the active UI language for the booking date picker's custom format.</summary>
    public string DatePickerFormat => UiLanguages.Current.DatePattern;

    public bool IsSpentOnToday => SpentOn?.Date == _clock.Today();

    public bool IsSpentOnYesterday => SpentOn?.Date == _clock.Today().AddDays(-1);

    public bool IsSpentOnOtherDate => SpentOn.HasValue && !IsSpentOnToday && !IsSpentOnYesterday;

    public string SpentOnShortLabel =>
        IsSpentOnOtherDate
            ? UiFormats.ShortWeekday(SpentOn!.Value)
            : UiText.Instance[TextKeys.BookingDatePlaceholder];

    public string BookActionLabel =>
        TimeEntryHours.TryParsePositive(Hours, out var parsed)
            ? UiText.Instance.Get(TextKeys.BookingActionBook, UiFormats.Hours(parsed))
            : UiText.Instance[TextKeys.BookingActionBookPlain];

    private static readonly double[] QuickHourValues = [0.25, 0.5, 1, 2, 4, 8];

    /// <summary>Quick-pick durations offered as chips; <see cref="QuickHourChip.Label"/> uses <see cref="UiFormats.Hours"/> while <see cref="QuickHourChip.Value"/> stays unitless for the hours field.</summary>
    public IReadOnlyList<QuickHourChip> QuickHours =>
        QuickHourValues.Select(hours => new QuickHourChip(
            hours.ToString("0.##", CultureInfo.InvariantCulture),
            UiFormats.Hours(hours))).ToList();

    /// <summary>Example value for the hours field placeholder (1,5 in German, 1.5 in English).</summary>
    public string HoursPlaceholder => UiFormats.HoursInput(1.5);

    /// <summary>Prefixed example for the hours field placeholder (z. B. 1,5 in German, e.g. 1.5 in English).</summary>
    public string HoursExamplePlaceholder => UiText.Instance.Get(TextKeys.BookingHoursExample, HoursPlaceholder);

    [RelayCommand]
    private void SetHours(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            Hours = value;
        }
    }

    /// <summary>"Today" and "yesterday" depend on the calendar as well as on the chosen date.</summary>
    internal void NotifyRelativeDates()
    {
        OnPropertyChanged(nameof(IsSpentOnToday));
        OnPropertyChanged(nameof(IsSpentOnYesterday));
        OnPropertyChanged(nameof(IsSpentOnOtherDate));
        OnPropertyChanged(nameof(SpentOnShortLabel));
    }

    partial void OnSpentOnChanged(DateTime? value)
    {
        NotifyRelativeDates();
        if (value.HasValue)
        {
            CalendarDisplayDate = value.Value;
        }

        OnPropertyChanged(nameof(SelectedDateLabel));
        SetValidation(LocalizedMessage.None);
        _page.BookingDateChanged(this);
    }

    partial void OnHoursChanged(string value)
    {
        OnPropertyChanged(nameof(BookActionLabel));
        SetValidation(LocalizedMessage.None);
        SetRowStatus(LocalizedMessage.None);
    }

    partial void OnCommentsChanged(string value) =>
        OnPropertyChanged(nameof(EntryDetailsHeader));

    protected override void OnActivitySelected()
    {
        SetValidation(LocalizedMessage.None);
        SetRowStatus(LocalizedMessage.None);
    }

    public async Task LoadActivitiesAsync(CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _connection);
        if (await LoadFormAsync(Ticket.Id, Ticket.Project?.Id, linked.Token) &&
            CustomFields.Any(field => field.IsRequired && string.IsNullOrWhiteSpace(field.Value)))
        {
            AreDetailsExpanded = true;
        }
    }

    /// <summary>Keeps what the user has already chosen.</summary>
    protected override TimeEntryActivityDto? PickActivity(AppSettings current) =>
        SelectedActivity is { } chosen && Activities.Any(activity => activity.Id == chosen.Id)
            ? chosen
            : base.PickActivity(current);

    protected override void OnCustomFieldsChanged()
    {
        OnPropertyChanged(nameof(HasEntryDetails));
        OnPropertyChanged(nameof(EntryDetailsHeader));
    }

    [RelayCommand]
    private void SetSpentOnToday()
    {
        SetSpentOnDate(_clock.Today());
    }

    [RelayCommand]
    private void SetSpentOnYesterday()
    {
        SetSpentOnDate(_clock.Today().AddDays(-1));
    }

    private void SetSpentOnDate(DateTime date)
    {
        SpentOn = date;
        CalendarDisplayDate = date;
    }

    [RelayCommand]
    private void OpenInBrowser()
    {
        var settings = _appSettingsService.Load();
        if (_links.TryOpenIssue(settings.BaseUrl, Ticket.Id))
        {
            RemoveWarning(TextKeys.LinkOpenFailed);
        }
        else
        {
            AddWarning(TextKeys.LinkOpenFailed);
        }
    }

    [RelayCommand]
    private async Task CreateTimeEntryAsync()
    {
        if (!IsCurrentConnection) return;
        if (IsSubmitting)
        {
            return;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            SetValidation(LocalizedMessage.FromKey(TextKeys.BookingValidationHours));
            return;
        }

        if (SelectedActivity is null)
        {
            SetValidation(LocalizedMessage.FromKey(TextKeys.BookingValidationActivity));
            return;
        }

        if (SpentOn is null)
        {
            SetValidation(LocalizedMessage.FromKey(TextKeys.BookingValidationDate));
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            SetValidation(customFieldError.Value);
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _page.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        var submittedDate = SpentOn.Value;
        var submittedComments = Comments;
        var submittedTimerTime = _takenTimerTime;
        var submittedFields = TimeEntryCustomFieldSupport.Capture(CustomFields);
        try
        {
            IsSubmitting = true;
            ClearWarnings();
            SetValidation(LocalizedMessage.None);
            SetRowStatus(LocalizedMessage.FromKey(TextKeys.BookingCreating));

            var result = await _timeEntryService.CreateTimeEntryAsync(
                settings.GetConnection(),
                new TimeEntryRequest
                {
                    IssueId = Ticket.Id,
                    Hours = parsedHours,
                    SpentOn = RedmineDates.FormatSpentOn(submittedDate),
                    ActivityId = SelectedActivity.Id,
                    Comments = submittedComments,
                    CustomFields = TimeEntryCustomFields.ToRequest(submittedFields).ToList()
                });

            if (!IsCurrentConnection) return;
            SetRowStatus(result.Success
                ? LocalizedMessage.FromKey(TextKeys.BookingBooked, parsedHours, submittedDate)
                : result.Localized);
            _page.SetStatus(result.Localized);
            if (!result.Success && TimeEntryCustomFieldSupport.MentionsField(result.Message, CustomFields))
            {
                AreDetailsExpanded = true;
            }

            if (result.Success)
            {
                if (Comments == submittedComments) Comments = string.Empty;
                ConsumeTakenTimerTime(submittedTimerTime);
                try
                {
                    TimeEntryCustomFields.SaveDefaults(_appSettingsService, submittedFields);
                    await _appSettingsService.FlushAsync();
                }
                catch (Exception ex)
                {
                    ErrorLog.Report(ex);
                    AddWarning(TextKeys.BookingSavedDefaultsWarning);
                }
                if (!IsCurrentConnection) return;
                try { await _page.HandleEntryCreatedAsync(this, submittedDate); }
                catch (Exception ex)
                {
                    ErrorLog.Report(ex);
                    AddWarning(TextKeys.BookingSavedOverviewWarning);
                }
            }
            else if (result.Outcome == TimeEntryOutcome.Unknown)
            {
                await _page.RefreshAfterUnknownOutcomeAsync();
            }
        }
        catch (Exception ex)
        {
            if (!IsCurrentConnection) return;
            SetRowStatus(LocalizedMessage.FromException(ex));
            _page.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingTicketError, Ticket.Id, ex));
        }
        finally
        {
            IsSubmitting = false;
        }
    }
}

/// <summary>A quick-pick duration chip: <see cref="Value"/> is the unitless hours input and <see cref="Label"/> is the formatted display with unit.</summary>
public sealed record QuickHourChip(string Value, string Label);
