namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Diagnostics;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

/// <summary>What is booked today, with each entry open to changes.</summary>
public partial class TodayEntriesViewModel(
    IAppSettingsService settings,
    ITimeEntryService timeEntries,
    TimeProvider clock,
    IBookingPage page) : ViewModelBase, ITodayEntries, IDisposable
{
    private readonly LatestOperation _load = new(settings.Connection);
    private readonly Dictionary<int, TodayTimeEntryRowViewModel> _rows = [];
    private readonly HashSet<int> _deletedIds = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BookedHoursDisplay))]
    private double bookedHours;

    /// <summary>Raised with the whole week that a load brought.</summary>
    public event EventHandler<LoadedWeek>? Loaded;

    public ObservableCollection<TodayTimeEntryRowViewModel> Entries { get; } = [];

    public string BookedHoursDisplay => UiFormats.Hours(BookedHours);

    public bool HasEntries => Entries.Count > 0;

    public string Summary => Entries.Count switch
    {
        0 => UiText.Instance[TextKeys.BookingTodayNone],
        1 => UiText.Instance[TextKeys.BookingTodayOne],
        _ => UiText.Instance.Get(TextKeys.BookingTodayMany, Entries.Count)
    };

    [RelayCommand]
    public async Task ReloadAsync() => await RefreshAsync();

    public async Task<bool> RefreshAsync()
    {
        var current = settings.Load();
        using var operation = _load.Start();
        try
        {
            if (string.IsNullOrWhiteSpace(current.ApiKey))
            {
                Entries.Clear();
                BookedHours = 0;
                NotifyEntries();
                return false;
            }

            var monday = WorkCalendar.MondayOf(clock.Today());
            var result = await timeEntries.GetMyTimeEntriesAsync(
                current.GetConnection(), monday, monday.AddDays(6), operation.Token);
            if (!operation.IsCurrent)
            {
                return false;
            }

            if (!result.Success)
            {
                page.SetStatus(result.Localized);
                return false;
            }

            Publish(result.Entries);
            Loaded?.Invoke(this, new LoadedWeek(monday, result.Entries));
            return true;
        }
        catch (OperationCanceledException) when (!operation.IsCurrent)
        {
            return false;
        }
    }

    /// <summary>Takes over newer entries that something else loaded, if their week contains today.</summary>
    public void Show(LoadedWeek week)
    {
        if (week.Monday == WorkCalendar.MondayOf(clock.Today()))
        {
            Publish(week.Entries);
        }
    }

    public void StartNewDay()
    {
        // Yesterday's figures must not stay visible as today's while the new day loads.
        Publish([]);
        RefreshAsync().Forget();
    }

    public void Remove(TodayTimeEntryRowViewModel row)
    {
        _deletedIds.Add(row.EntryId);
        _rows.Remove(row.EntryId);
        Entries.Remove(row);
        BookedHours = Math.Max(0, BookedHours - row.BookedHours);
        NotifyEntries();
    }

    public void Clear()
    {
        _load.Cancel();
        _rows.Clear();
        _deletedIds.Clear();
        Entries.Clear();
        BookedHours = 0;
        NotifyEntries();
    }

    private void Publish(IReadOnlyList<TimeEntryDto> entries)
    {
        var tickets = settings.Load().CachedTickets;
        var todayKey = RedmineDates.FormatSpentOn(clock.Today());
        var today = entries
            .Where(entry => !_deletedIds.Contains(entry.Id) && string.Equals(entry.Spent_On, todayKey, StringComparison.Ordinal))
            .OrderByDescending(entry => entry.Hours)
            .ThenBy(entry => entry.GetIssueId())
            .ToList();
        var ids = today.Select(entry => entry.Id).ToHashSet();
        foreach (var stale in _rows.Values.Where(row => !ids.Contains(row.EntryId) && !row.HasPendingUserState).ToList())
        {
            _rows.Remove(stale.EntryId);
        }

        Entries.Clear();
        foreach (var entry in today)
        {
            var ticket = tickets.FirstOrDefault(ticket => ticket.Id == entry.GetIssueId());
            if (_rows.TryGetValue(entry.Id, out var row))
            {
                row.UpdateEntry(entry, ticket);
            }
            else
            {
                row = new TodayTimeEntryRowViewModel(page, this, entry, ticket, settings, timeEntries);
                _rows.Add(entry.Id, row);
            }

            Entries.Add(row);
        }

        // What the user is changing right now stays, even when the server no longer lists it for today.
        foreach (var pending in _rows.Values.Where(row => !ids.Contains(row.EntryId)))
        {
            Entries.Add(pending);
        }

        BookedHours = Math.Round(today.Sum(entry => _rows[entry.Id] is { IsBusy: true } row ? row.BookedHours : entry.Hours), 2);
        NotifyEntries();
    }

    private void NotifyEntries()
    {
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(Summary));
    }

    public void Dispose()
    {
        _load.Dispose();
        GC.SuppressFinalize(this);
    }
}
