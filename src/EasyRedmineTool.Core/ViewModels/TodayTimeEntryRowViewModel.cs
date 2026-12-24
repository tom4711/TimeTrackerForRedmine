namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Globalization;

#pragma warning disable CA1001 // A load ends with the form or the connection, so nothing outlives the row.
public partial class TodayTimeEntryRowViewModel : BookingFormViewModel
#pragma warning restore CA1001
{
    private readonly TimeEntriesViewModel _parent;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ITimeEntryService _timeEntryService;
    private TimeEntryDto _entry;
    private bool _isDeleted;
    private bool _awaitsServerState;
    private readonly LatestOperation _formLoad;
    private readonly CancellationToken _connection;
    private bool IsCurrentConnection => !_connection.IsCancellationRequested;

    // The warning is kept as state and rendered on read, so it follows the active language.
    private LocalizedMessage _warning;
    public string WarningMessage => _warning.Render();
    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(WarningMessage);

    private void SetWarning(LocalizedMessage message)
    {
        _warning = message;
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
    }

    [ObservableProperty]
    private string hours = string.Empty;

    [ObservableProperty]
    private string comments = string.Empty;

    [ObservableProperty]
    private bool isEditing;

    [ObservableProperty]
    private bool isDeleteConfirmationVisible;

    [ObservableProperty]
    private bool isBusy;

    public TodayTimeEntryRowViewModel(
        TimeEntriesViewModel parent,
        TimeEntryDto entry,
        IssueDto? cachedTicket,
        IAppSettingsService appSettingsService,
        ITimeEntryService timeEntryService) : base(appSettingsService, timeEntryService)
    {
        _parent = parent;
        _entry = entry;
        CachedTicket = cachedTicket;
        _appSettingsService = appSettingsService;
        _timeEntryService = timeEntryService;
        _connection = appSettingsService.Connection.Token;
        _formLoad = new(appSettingsService.Connection);

        Hours = entry.Hours.ToString("0.##", CultureInfo.InvariantCulture);
        Comments = entry.Comments;
    }

    internal double BookedHours => _entry.Hours;
    internal bool HasPendingUserState => IsEditing || IsBusy || IsDeleteConfirmationVisible;
    internal void UpdateEntry(TimeEntryDto entry, IssueDto? ticket)
    {
        if (IsBusy || (IsEditing && !_awaitsServerState)) return;
        _entry = entry;
        CachedTicket = ticket;
        NotifyCommittedValues();
    }

    private void NotifyCommittedValues()
    {
        OnPropertyChanged(nameof(TicketLabel));
        OnPropertyChanged(nameof(HoursDisplay));
        OnPropertyChanged(nameof(ActivityName));
        OnPropertyChanged(nameof(CommentsDisplay));
    }

    public int EntryId => _entry.Id;

    public int IssueId => _entry.GetIssueId();

    public IssueDto? CachedTicket { get; private set; }

    public string TicketLabel
    {
        get
        {
            var subject = CachedTicket?.Subject;
            if (string.IsNullOrWhiteSpace(subject))
            {
                subject = _entry.Issue?.GetDisplaySubject();
            }

            return string.IsNullOrWhiteSpace(subject)
                ? $"#{IssueId}"
                : $"#{IssueId} · {subject}";
        }
    }

    public string HoursDisplay => UiFormats.Hours(_entry.Hours);

    public string ActivityName =>
        _entry.Activity?.Name ?? UiText.Instance.Get(TextKeys.BookingActivityFallback, _entry.Activity_Id);

    public string CommentsDisplay =>
        string.IsNullOrWhiteSpace(_entry.Comments) ? "—" : _entry.Comments;

    partial void OnIsEditingChanged(bool value)
    {
        if (value)
        {
            Hours = _entry.Hours.ToString("0.##", CultureInfo.InvariantCulture);
            Comments = _entry.Comments;
            LoadEditFormAsync().Forget();
        }
        else
        {
            IsDeleteConfirmationVisible = false;
            _formLoad.Cancel();
            ClearCustomFields();
        }
    }

    [RelayCommand]
    private void BeginEdit()
    {
        _parent.EnsureTodayOverviewExpanded();
        IsDeleteConfirmationVisible = false;
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditing = false;
    }

    [RelayCommand]
    private void RequestDelete()
    {
        _parent.EnsureTodayOverviewExpanded();
        IsEditing = false;
        IsDeleteConfirmationVisible = true;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        IsDeleteConfirmationVisible = false;
    }

    [RelayCommand]
    private async Task SaveEditAsync()
    {
        if (!IsCurrentConnection || _isDeleted) return;
        if (IsBusy)
        {
            return;
        }

        if (!TimeEntryHours.TryParsePositive(Hours, out var parsedHours))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryHoursInvalid, EntryId));
            return;
        }

        if (SelectedActivity is null)
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryActivityMissing, EntryId));
            return;
        }

        var customFieldError = TimeEntryCustomFieldSupport.Validate(CustomFields);
        if (customFieldError is not null)
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryError, EntryId, customFieldError.Value));
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        var submittedComments = Comments;
        var submittedActivity = SelectedActivity;
        var submittedFields = TimeEntryCustomFieldSupport.Capture(CustomFields);
        try
        {
            IsBusy = true;
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryUpdating, EntryId));

            var result = await _timeEntryService.UpdateTimeEntryAsync(
                settings.GetConnection(),
                EntryId,
                new TimeEntryRequest
                {
                    IssueId = IssueId,
                    Hours = parsedHours,
                    SpentOn = _entry.Spent_On,
                    ActivityId = submittedActivity.Id,
                    Comments = submittedComments,
                    CustomFields = TimeEntryCustomFields.ToRequest(submittedFields).ToList()
                });

            if (!IsCurrentConnection || _isDeleted) return;
            _parent.SetStatus(result.Localized);
            if (result.Success)
            {
                _entry.Hours = parsedHours;
                _entry.Comments = submittedComments;
                _entry.Activity = submittedActivity;
                _entry.Activity_Id = submittedActivity.Id;
                _entry.Custom_Fields = submittedFields.Select(field => new TimeEntryCustomFieldValueDto
                {
                    Id = field.Id, Name = field.Name, Value = field.Value
                }).ToList();
                NotifyCommittedValues();
                IsEditing = false;
                try
                {
                    TimeEntryCustomFields.SaveDefaults(_appSettingsService, submittedFields);
                    await _appSettingsService.FlushAsync();
                }
                catch (Exception ex)
                {
                    ErrorLog.Report(ex);
                    SetWarning(LocalizedMessage.FromKey(TextKeys.BookingEntryDefaultsWarning));
                    if (IsCurrentConnection) _parent.SetWarningMessage(_warning);
                }
                if (IsCurrentConnection) await RefreshAfterCommitAsync();
            }
            else if (result.Outcome == TimeEntryOutcome.Unknown)
            {
                await RefreshAfterUnknownOutcomeAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ConfirmDeleteAsync()
    {
        if (!IsCurrentConnection || _isDeleted) return;
        if (IsBusy)
        {
            return;
        }

        var settings = _appSettingsService.Load();
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingApiKeyMissing));
            return;
        }

        try
        {
            IsBusy = true;
            _parent.SetStatus(LocalizedMessage.FromKey(TextKeys.BookingEntryDeleting, EntryId));

            var result = await _timeEntryService.DeleteTimeEntryAsync(
                settings.GetConnection(),
                EntryId);

            if (!IsCurrentConnection || _isDeleted) return;
            _parent.SetStatus(result.Localized);
            if (result.Success)
            {
                IsDeleteConfirmationVisible = false;
                _isDeleted = true;
                _parent.RemoveCommittedEntry(this);
                await RefreshAfterCommitAsync();
            }
            else if (result.Outcome == TimeEntryOutcome.Unknown)
            {
                IsDeleteConfirmationVisible = false;
                await RefreshAfterUnknownOutcomeAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Takes over the committed values from the server; an open edit form keeps its input.</summary>
    private async Task RefreshAfterUnknownOutcomeAsync()
    {
        IsBusy = false;
        _awaitsServerState = true;
        try
        {
            await _parent.RefreshAfterUnknownOutcomeAsync();
        }
        finally
        {
            _awaitsServerState = false;
        }
    }

    private async Task RefreshAfterCommitAsync()
    {
        var commitMessage = _parent.Status;
        try
        {
            if (await _parent.RefreshTodayCoreAsync()) return;
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
        }
        if (IsCurrentConnection)
        {
            _parent.SetStatus(commitMessage);
            SetWarning(LocalizedMessage.FromKey(TextKeys.BookingEntryOverviewWarning));
            _parent.SetWarningMessage(_warning);
        }
    }

    private async Task LoadEditFormAsync()
    {
        using var operation = _formLoad.Start();
        try
        {
            await LoadFormAsync(IssueId, CachedTicket?.Project?.Id, operation.Token, _entry.Custom_Fields);
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            // The form was closed or opened again.
        }
        catch (Exception ex)
        {
            ErrorLog.Report(ex);
            SetWarning(LocalizedMessage.FromKey(TextKeys.BookingEntryFormLoadFailed));
        }
    }

    protected override TimeEntryActivityDto? PickActivity(AppSettings current) =>
        Activities.FirstOrDefault(activity => activity.Id == _entry.Activity_Id)
        ?? Activities.FirstOrDefault(activity => activity.Id == _entry.Activity?.Id)
        ?? Activities.FirstOrDefault();
}
