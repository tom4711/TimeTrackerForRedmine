namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;

using System.Collections.ObjectModel;

/// <summary>All own time entries of one week.</summary>
public sealed record LoadedWeek(DateTime Monday, IReadOnlyList<TimeEntryDto> Entries);

/// <summary>The week around the booking date: hours per weekday and the entries of the chosen day.</summary>
public partial class BookingWeekViewModel(
    IAppSettingsService settings,
    ITimeEntryService timeEntries,
    Action<DateTime> chooseDate) : ViewModelBase, IDisposable
{
    private readonly LatestOperation _load = new(settings.Connection);
    private DateTime? _selected;

    // Stay on the last loaded week until another one has arrived.
    private DateTime? _shownDate;
    private LoadedWeek? _week;
    private LocalizedMessage _error;

    /// <summary>Raised with the entries that a load brought.</summary>
    public event EventHandler<LoadedWeek>? Loaded;

    public ObservableCollection<BookingWeekdayCell> Weekdays { get; } = [];

    public ObservableCollection<BookingDayLine> DayLines { get; } = [];

    public string DayTitle { get; private set; } = string.Empty;

    public string DayTotal { get; private set; } = string.Empty;

    public string WeekendHint { get; private set; } = string.Empty;

    public bool HasWeekendHint => !string.IsNullOrWhiteSpace(WeekendHint);

    public string Error => _error.Render();

    public bool HasError => !_error.IsEmpty;

    public bool DayIsEmpty =>
        !HasError &&
        DayLines.Count == 0 &&
        _selected is { } selected &&
        Monday == WorkCalendar.MondayOf(selected);

    /// <summary>The loaded week; null before the first one.</summary>
    public DateTime? Monday => _week?.Monday;

    /// <summary>The latest <see cref="ShowAsync"/>.</summary>
    internal Task<bool> LoadTask { get; private set; } = Task.FromResult(false);

    /// <summary>True when this request replaced the week that is shown.</summary>
    /// <param name="reload">Asks the server also when the week is already loaded.</param>
    public Task<bool> ShowAsync(DateTime? date, bool reload = false) => LoadTask = LoadAsync(date, reload);

    /// <summary>Takes over newer entries that something else loaded, if they are those of the shown week.</summary>
    public void Show(LoadedWeek week)
    {
        if (Monday != week.Monday)
        {
            return;
        }

        _week = week;
        Publish();
    }

    public void Clear()
    {
        _load.Cancel();
        _selected = null;
        _shownDate = null;
        _week = null;
        _error = LocalizedMessage.None;
        Weekdays.Clear();
        DayLines.Clear();
        DayTitle = string.Empty;
        DayTotal = string.Empty;
        WeekendHint = string.Empty;
        Notify();
    }

    public override void RefreshLocalized()
    {
        base.RefreshLocalized();
        Publish();
    }

    [RelayCommand]
    private void ShowPrevious() => Shift(-7);

    [RelayCommand]
    private void ShowNext() => Shift(7);

    [RelayCommand]
    private void SelectDate(DateTime date) => chooseDate(date);

    private void Shift(int days)
    {
        if (_selected is { } date)
        {
            chooseDate(date.AddDays(days));
        }
    }

    private async Task<bool> LoadAsync(DateTime? date, bool reload)
    {
        // Also when nothing has to be loaded: a week that still comes in is no longer the one shown.
        _load.Cancel();
        _selected = date;
        if (date is not { } selected)
        {
            return false;
        }

        var monday = WorkCalendar.MondayOf(selected);
        if (!reload && Monday == monday)
        {
            _shownDate = selected;
            _error = LocalizedMessage.None;
            Publish();
            return false;
        }

        var current = settings.Load();
        if (string.IsNullOrWhiteSpace(current.ApiKey))
        {
            return false;
        }

        using var operation = _load.Start();
        try
        {
            var result = await timeEntries.GetMyTimeEntriesAsync(
                current.GetConnection(), monday, monday.AddDays(6), operation.Token);
            if (!operation.IsCurrent)
            {
                return false;
            }

            if (!result.Success)
            {
                _error = result.Localized;
                Notify();
                return false;
            }

            _week = new LoadedWeek(monday, result.Entries);
            _shownDate = selected;
            _error = LocalizedMessage.None;
            Publish();
            Loaded?.Invoke(this, _week);
            return true;
        }
        catch (Exception) when (!operation.IsCurrent)
        {
            return false;
        }
        catch (Exception ex)
        {
            _error = LocalizedMessage.FromKey(TextKeys.TimeEntriesLoadFailed, ex.Message);
            Notify();
            return false;
        }
    }

    private void Publish()
    {
        if (_week is null || _shownDate is not { } shown || _week.Monday != WorkCalendar.MondayOf(shown))
        {
            return;
        }

        var subjects = settings.Load().CachedTickets
            .GroupBy(ticket => ticket.Id)
            .ToDictionary(group => group.Key, group => group.First().Subject);
        var projection = BookingWeek.Project(shown, _week.Entries, id => subjects.GetValueOrDefault(id));
        Weekdays.Clear();
        foreach (var day in projection.Weekdays)
        {
            Weekdays.Add(day);
        }

        DayLines.Clear();
        foreach (var line in projection.Lines)
        {
            DayLines.Add(line);
        }

        DayTitle = projection.DayTitle;
        DayTotal = projection.DayTotal;
        WeekendHint = projection.WeekendHint;
        Notify();
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(DayTitle));
        OnPropertyChanged(nameof(DayTotal));
        OnPropertyChanged(nameof(WeekendHint));
        OnPropertyChanged(nameof(HasWeekendHint));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(DayIsEmpty));
    }

    public void Dispose()
    {
        _load.Dispose();
        GC.SuppressFinalize(this);
    }
}
