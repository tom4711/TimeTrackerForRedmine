namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

/// <summary>What a series would book.</summary>
public sealed record SeriesPlan(RedmineConnection Connection, int IssueId, IReadOnlyList<DateTime> Dates, DateTime From, DateTime To, double Hours);

public sealed record SeriesPreviewResult(bool Success, LocalizedMessage Message);

/// <summary>The planned days of a series: which are already booked and which the user wants to book.</summary>
public sealed partial class SeriesPreviewViewModel : ViewModelBase, IDisposable
{
    private readonly ITimeEntryService _timeEntries;
    private readonly LatestOperation _load;

    /// <summary>The days, once their existing entries are known.</summary>
    [ObservableProperty]
    private bool isReady;

    [ObservableProperty]
    private bool isLoading;

    public SeriesPreviewViewModel(ITimeEntryService timeEntries, ConnectionContext connection)
    {
        _timeEntries = timeEntries;
        _load = new(connection, busy => IsLoading = busy);
    }

    /// <summary>Raised when the days or their selection changed.</summary>
    public event EventHandler? Changed;

    public ObservableCollection<SeriesBookingPreviewRowViewModel> Rows { get; } = [];

    /// <summary>The same days laid out as whole weeks (Monday to Sunday).</summary>
    public ObservableCollection<SeriesCalendarCellViewModel> CalendarCells { get; } = [];

    /// <summary>Another number means that the days were dropped or are loaded again.</summary>
    internal int Version { get; private set; }

    public IReadOnlyList<SeriesBookingPreviewRowViewModel> SelectedRows =>
        [.. Rows.Where(row => row.IsSelected).OrderBy(row => row.Date)];

    public string TotalLabel
    {
        get
        {
            var selected = SelectedRows;
            var hours = UiFormats.Hours(selected.Sum(row => row.Hours));
            return selected.Count == 1
                ? UiText.Instance.Get(TextKeys.SeriesTotalOne, hours)
                : UiText.Instance.Get(TextKeys.SeriesTotalMany, selected.Count, hours);
        }
    }

    public string ConflictLabel
    {
        get
        {
            var skipped = Rows.Count(row => row.HasConflict && !row.IsSelected);
            var doubled = Rows.Count(row => row.HasConflict && row.IsSelected);
            var parts = new List<string>();
            if (skipped > 0)
            {
                parts.Add(skipped == 1
                    ? UiText.Instance[TextKeys.SeriesConflictSkippedOne]
                    : UiText.Instance.Get(TextKeys.SeriesConflictSkippedMany, skipped));
            }

            if (doubled > 0)
            {
                parts.Add(doubled == 1
                    ? UiText.Instance[TextKeys.SeriesConflictDoubledOne]
                    : UiText.Instance.Get(TextKeys.SeriesConflictDoubledMany, doubled));
            }

            return parts.Count == 0 ? UiText.Instance[TextKeys.SeriesConflictNone] : string.Join(" ", parts);
        }
    }

    public string BookActionLabel => Rows.Count(row => row.IsSelected) is var count && count == 1
        ? UiText.Instance[TextKeys.SeriesBookOne]
        : UiText.Instance.Get(TextKeys.SeriesBookMany, count);

    /// <summary>Null when a newer load, a change of the inputs or another connection replaced this one.</summary>
    /// <param name="booked">Days just booked, in case the server does not list them yet.</param>
    /// <param name="selected">Keeps this selection instead of selecting every day without a conflict.</param>
    public async Task<SeriesPreviewResult?> LoadAsync(
        SeriesPlan plan,
        IReadOnlyCollection<DateTime>? booked = null,
        IReadOnlySet<DateTime>? selected = null)
    {
        Version++;
        using var operation = _load.Start();
        try
        {
            var existing = await _timeEntries.GetMyTimeEntriesAsync(plan.Connection, plan.From, plan.To, operation.Token);
            if (!operation.IsCurrent) return null;
            if (!existing.Success) return new(false, existing.Localized);

            var conflicts = SeriesBookingPlanner.FindConflictDates(plan.IssueId, existing.Entries);
            conflicts.UnionWith(booked ?? []);
            Rows.Clear();
            foreach (var date in plan.Dates)
            {
                var row = new SeriesBookingPreviewRowViewModel(date, plan.Hours, conflicts.Contains(date), NotifyChanged);
                if (selected is not null) row.IsSelected = !row.HasConflict && selected.Contains(date);
                Rows.Add(row);
            }

            IsReady = true;
            RebuildCalendar();
            NotifyChanged();
            return new(true, LocalizedMessage.FromKey(TextKeys.SeriesStatusPreview, Rows.Count, Rows.Count(row => row.HasConflict)));
        }
        catch (OperationCanceledException) when (!operation.IsCurrent)
        {
            return null;
        }
    }

    public void Clear()
    {
        _load.Cancel();
        Version++;
        IsReady = false;
        Rows.Clear();
        RebuildCalendar();
        NotifyChanged();
    }

    [RelayCommand]
    private void SelectAll() => Select(_ => true);

    [RelayCommand]
    private void SelectNone() => Select(_ => false);

    [RelayCommand]
    private void DeselectConflicts() => Select(row => row.IsSelected && !row.HasConflict);

    private void Select(Func<SeriesBookingPreviewRowViewModel, bool> isSelected)
    {
        foreach (var row in Rows)
        {
            row.IsSelected = isSelected(row);
        }
    }

    private void RebuildCalendar()
    {
        foreach (var cell in CalendarCells)
        {
            cell.Detach();
        }

        CalendarCells.Clear();
        if (Rows.Count == 0)
        {
            return;
        }

        var rowsByDate = Rows.ToDictionary(row => row.Date);
        var end = WorkCalendar.MondayOf(rowsByDate.Keys.Max()).AddDays(6);
        for (var day = WorkCalendar.MondayOf(rowsByDate.Keys.Min()); day <= end; day = day.AddDays(1))
        {
            CalendarCells.Add(new SeriesCalendarCellViewModel(day, rowsByDate.GetValueOrDefault(day)));
        }
    }

    private void NotifyChanged()
    {
        OnPropertyChanged(nameof(TotalLabel));
        OnPropertyChanged(nameof(ConflictLabel));
        OnPropertyChanged(nameof(BookActionLabel));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _load.Dispose();
}
