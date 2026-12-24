namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

/// <summary>What every booking form has: the activities and additional fields that Redmine offers for a ticket.</summary>
public abstract partial class BookingFormViewModel(IAppSettingsService settings, ITimeEntryService timeEntries) : ViewModelBase
{
    [ObservableProperty]
    private TimeEntryActivityDto? selectedActivity;

    public ObservableCollection<TimeEntryActivityDto> Activities { get; } = [];

    public ObservableCollection<TimeEntryCustomFieldRowViewModel> CustomFields { get; } = [];

    public bool HasCustomFields => CustomFields.Count > 0;

    /// <summary>Chooses from the loaded, sorted <see cref="Activities"/>.</summary>
    protected virtual TimeEntryActivityDto? PickActivity(AppSettings current) =>
        DefaultActivitySelector.Pick(Activities, current.DefaultActivityName);

    protected virtual void OnActivitySelected()
    {
    }

    /// <summary>Fields were added or removed, or one got another value.</summary>
    protected virtual void OnCustomFieldsChanged()
    {
    }

    /// <summary>False when nothing could be loaded without an API key or the result is no longer wanted.</summary>
    /// <param name="existingValues">Values of the time entry that is edited; they win over recent ones and defaults.</param>
    protected async Task<bool> LoadFormAsync(
        int issueId,
        int? projectId,
        CancellationToken cancellationToken,
        IReadOnlyList<TimeEntryCustomFieldValueDto>? existingValues = null)
    {
        var current = settings.Load();
        if (string.IsNullOrWhiteSpace(current.ApiKey))
        {
            return false;
        }

        var connection = current.GetConnection();
        var activities = await timeEntries.GetActivitiesAsync(connection, issueId, projectId, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        Activities.Clear();
        foreach (var activity in activities.OrderBy(activity => activity.Name))
        {
            Activities.Add(activity);
        }

        SelectedActivity = PickActivity(current);

        var recentValues = await timeEntries.GetRecentCustomFieldValuesAsync(connection, issueId, projectId, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        ShowCustomFields(TimeEntryCustomFieldSupport.CreateRows(recentValues, current, existingValues));
        return true;
    }

    protected void ClearForm()
    {
        Activities.Clear();
        SelectedActivity = null;
        ClearCustomFields();
    }

    protected void ClearCustomFields() => ShowCustomFields([]);

    private void ShowCustomFields(IReadOnlyList<TimeEntryCustomFieldRowViewModel> rows)
    {
        CustomFields.Clear();
        foreach (var row in rows)
        {
            row.PropertyChanged += (_, _) => OnCustomFieldsChanged();
            CustomFields.Add(row);
        }

        OnPropertyChanged(nameof(HasCustomFields));
        OnCustomFieldsChanged();
    }

    partial void OnSelectedActivityChanged(TimeEntryActivityDto? value) => OnActivitySelected();
}
